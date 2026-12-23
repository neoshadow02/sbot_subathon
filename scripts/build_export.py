#!/usr/bin/env python3
"""
Deterministic Dual-Package Builder & Verifier for sbot_subathon (Streamer.bot v1.0.7+, schema v24).
Generates from scratch (no existing import.sb/update.sb required):
  - import.sb : Full Initial Setup (all Actions, Sub-Actions, Triggers, Commands, Timers, Queues)
  - update.sb : Safe Core-Update (ONLY Core Action with identical GUIDs; preserves user settings & Triggers)

Also writes SHA256SUMS, syncs plugin.catalog.json (version) & README.md (IMPORT_SB block),
and runs full structural, referential integrity, byte-parity, and secret/PII verification.

Usage:
  python scripts/build_export.py           # Generate import.sb, update.sb, SHA256SUMS, sync catalog & README
  python scripts/build_export.py --verify  # Verify import.sb, update.sb, SHA256SUMS, catalog, README & XAML
"""

import argparse
import base64
import gzip
import hashlib
import json
import pathlib
import re
import sys
import xml.etree.ElementTree as ET

REPO_ROOT = pathlib.Path(__file__).resolve().parent.parent
MAIN_CS_PATH = REPO_ROOT / "main.cs"
IMPORT_SB_PATH = REPO_ROOT / "import.sb"
UPDATE_SB_PATH = REPO_ROOT / "update.sb"
SHA256SUMS_PATH = REPO_ROOT / "SHA256SUMS"
README_PATH = REPO_ROOT / "README.md"
CATALOG_JSON_PATH = REPO_ROOT / "plugin.catalog.json"

DEFAULT_QUEUE_ID = "00000000-0000-0000-0000-000000000000"

# Fixed deterministic Core GUIDs (MUST remain stable across releases to prevent duplicates on re-import!)
CORE_ACTION_ID = '66394e95-0c16-4960-bcb3-229718877be1'
CORE_CSHARP_SUBACTION_ID = '63aa9013-2509-404c-a200-f8e98173f7c7'

PORTABLE_REFERENCES = [
    'C:\\Windows\\Microsoft.NET\\Framework64\\v4.0.30319\\mscorlib.dll',
    'C:\\Windows\\Microsoft.NET\\Framework64\\v4.0.30319\\System.dll',
    'C:\\Windows\\Microsoft.NET\\Framework64\\v4.0.30319\\System.Core.dll',
    '.\\Newtonsoft.Json.dll',
    'C:\\Windows\\Microsoft.NET\\Framework64\\v4.0.30319\\WPF\\PresentationFramework.dll',
    'C:\\Windows\\Microsoft.NET\\Framework64\\v4.0.30319\\WPF\\PresentationCore.dll',
    'C:\\Windows\\Microsoft.NET\\Framework64\\v4.0.30319\\WPF\\WindowsBase.dll',
    'C:\\Windows\\Microsoft.NET\\Framework64\\v4.0.30319\\System.Xaml.dll',
]

FORBIDDEN_SECRET_PATTERNS = [
    r"C:\\Users\\",
    r"D:\\",
    r"eyJhbGci",
    r"ghp_",
    r"github_pat_",
    r"oauth:",
    r"Bearer ",
]


def extract_script_version(main_cs_text: str) -> str:
    m = re.search(r'private\s+const\s+string\s+ScriptVersion\s*=\s*"([^"]+)"\s*;', main_cs_text)
    if not m:
        raise ValueError("Could not find ScriptVersion constant in main.cs")
    return m.group(1)


def make_core_csharp(
    name: str,
    bytecode_b64: str,
    guid: str,
    index: int = 0,
    parent_id=None,
    description=None,
    precompile: bool = True,
    delay_start: bool = False,
    save_result: bool = False,
    save_to_var=None,
    enabled: bool = True,
    weight: float = 0.0,
    extra: dict = None,
) -> dict:
    obj = {
        "name": name,
        "description": description,
        "byteCode": bytecode_b64,
        "precompile": precompile,
        "delayStart": delay_start,
        "saveResultToVariable": save_result,
        "saveToVariable": save_to_var,
        "references": list(PORTABLE_REFERENCES),
        "id": guid,
        "weight": weight,
        "type": 99999,
        "parentId": parent_id,
        "enabled": enabled,
        "index": index,
    }
    if extra:
        obj.update(extra)
    return obj


def make_exec_method(
    method: str,
    guid: str,
    index: int = 0,
    parent_id=None,
    run_on_ui_thread: bool = False,
    save_result: bool = False,
    save_to_var=None,
    enabled: bool = True,
) -> dict:
    return {
        "executeCodeId": CORE_CSHARP_SUBACTION_ID,
        "method": method,
        "runOnUiThread": run_on_ui_thread,
        "saveResultToVariable": save_result,
        "saveToVariable": save_to_var,
        "id": guid,
        "weight": 0.0,
        "type": 99998,
        "parentId": parent_id,
        "enabled": enabled,
        "index": index,
    }


def make_comment(value: str, color: str, guid: str, index: int = 0, parent_id=None, enabled: bool = True) -> dict:
    return {
        "value": value,
        "color": color,
        "id": guid,
        "weight": 0.0,
        "type": 1009,
        "parentId": parent_id,
        "enabled": enabled,
        "index": index,
    }


def make_set_arg(
    var_name: str,
    value,
    guid: str,
    index: int = 0,
    auto_type: bool = False,
    parent_id=None,
    enabled: bool = True,
) -> dict:
    return {
        "variableName": var_name,
        "value": value,
        "autoType": auto_type,
        "id": guid,
        "weight": 0.0,
        "type": 123,
        "parentId": parent_id,
        "enabled": enabled,
        "index": index,
    }


def make_run_action(
    action_id: str,
    guid: str,
    index: int = 0,
    run_immediately: bool = True,
    parent_id=None,
    enabled: bool = True,
) -> dict:
    return {
        "actionId": action_id,
        "runImmedately": run_immediately,  # Exact Streamer.bot JSON key
        "id": guid,
        "weight": 0.0,
        "type": 4,
        "parentId": parent_id,
        "enabled": enabled,
        "index": index,
    }


def make_group(
    name: str,
    color: str,
    guid: str,
    index: int,
    sub_actions: list,
    random: bool = False,
    parent_id=None,
    enabled: bool = True,
) -> dict:
    return {
        "name": name,
        "color": color,
        "random": random,
        "subActions": sub_actions,
        "id": guid,
        "weight": 0.0,
        "type": 99900,
        "parentId": parent_id,
        "enabled": enabled,
        "index": index,
    }


def make_action(
    action_id: str,
    name: str,
    group: str,
    sub_actions: list,
    triggers: list = None,
    queue_id: str = DEFAULT_QUEUE_ID,
    enabled: bool = True,
    exclude_from_history: bool = False,
    exclude_from_pending: bool = False,
    always_run: bool = False,
    random_action: bool = False,
    concurrent: bool = False,
    collapsed_groups: list = None,
) -> dict:
    return {
        "id": action_id,
        "queue": queue_id,
        "enabled": enabled,
        "excludeFromHistory": exclude_from_history,
        "excludeFromPending": exclude_from_pending,
        "name": name,
        "group": group,
        "alwaysRun": always_run,
        "randomAction": random_action,
        "concurrent": concurrent,
        "triggers": triggers if triggers is not None else [],
        "subActions": sub_actions,
        "collapsedGroups": collapsed_groups if collapsed_groups is not None else [],
    }


def make_command(
    cmd_id: str,
    command_text: str,
    group: str,
    name: str = None,
    enabled: bool = True,
    include: bool = False,
    mode: int = 0,
    regex_explicit_capture: bool = False,
    location: int = 0,
    ignore_bot_account: bool = True,
    ignore_internal: bool = True,
    sources: int = 3,
    persist_counter: bool = False,
    persist_user_counter: bool = False,
    case_sensitive: bool = False,
    global_cooldown: int = 0,
    user_cooldown: int = 0,
    grant_type: int = 0,
    permitted_users: list = None,
    permitted_groups: list = None,
    ui_command: str = None,
) -> dict:
    return {
        "id": cmd_id,
        "name": name if name is not None else command_text.splitlines()[0],
        "enabled": enabled,
        "include": include,
        "mode": mode,
        "command": command_text,
        "regexExplicitCapture": regex_explicit_capture,
        "location": location,
        "ignoreBotAccount": ignore_bot_account,
        "ignoreInternal": ignore_internal,
        "sources": sources,
        "persistCounter": persist_counter,
        "persistUserCounter": persist_user_counter,
        "caseSensitive": case_sensitive,
        "globalCooldown": global_cooldown,
        "userCooldown": user_cooldown,
        "group": group,
        "grantType": grant_type,
        "permittedUsers": permitted_users if permitted_users is not None else [],
        "permittedGroups": permitted_groups if permitted_groups is not None else [],
        "_uiIwwMNAAL8h4D3YWTFGiJcGDYdb": ui_command if ui_command is not None else command_text,
    }


def make_command_trigger(cmd_id: str, trig_id: str, enabled: bool = True, exclusions: list = None) -> dict:
    return {
        "commandId": cmd_id,
        "id": trig_id,
        "type": 401,
        "enabled": enabled,
        "exclusions": exclusions if exclusions is not None else [],
    }


def make_timer_trigger(timer_id: str, trig_id: str, enabled: bool = True, exclusions: list = None) -> dict:
    return {
        "timerId": timer_id,
        "id": trig_id,
        "type": 701,
        "enabled": enabled,
        "exclusions": exclusions if exclusions is not None else [],
    }


def make_test_trigger(
    trig_id: str,
    variables: dict = None,
    include_variables: bool = True,
    enabled: bool = True,
    exclusions: list = None,
) -> dict:
    obj = {}
    if include_variables:
        obj["variables"] = variables if variables is not None else {}
    obj["id"] = trig_id
    obj["type"] = 702
    obj["enabled"] = enabled
    obj["exclusions"] = exclusions if exclusions is not None else []
    return obj


def make_timer(
    timer_id: str,
    name: str,
    interval: int,
    repeat: bool = True,
    enabled: bool = False,
    random_interval: bool = False,
    upper_interval: int = 0,
    lines: int = 0,
    counter: int = 0,
) -> dict:
    return {
        "id": timer_id,
        "name": name,
        "enabled": enabled,
        "repeat": repeat,
        "interval": interval,
        "randomInterval": random_interval,
        "upperInterval": upper_interval,
        "lines": lines,
        "counter": counter,
    }


def make_queue(queue_id: str, name: str, blocking: bool = True) -> dict:
    return {
        "id": queue_id,
        "name": name,
        "blocking": blocking,
    }


def build_export_objects(main_cs_bytes: bytes, version: str):
    bytecode_b64 = base64.b64encode(main_cs_bytes).decode("ascii")

    commands = [
        make_command('6d7ded1b-a278-4b4c-8f41-69f263ef4e6f', '!subathonStart', group='[sbot_subathon] Subathon', name='[SUBATHON CORE] - Control - Start', enabled=False, sources=7, permitted_groups=['Moderators']),
        make_command('44702999-74dd-4710-b370-0e1e50087d8c', '!subathonProgress', group='[sbot_subathon] Subathon', name='[SUBATHON CORE] - Info - Progress', enabled=False, sources=7),
        make_command('0fe76c79-9e0d-4f7c-9a3f-db612916b3e8', '!subathonCancel', group='[sbot_subathon] Subathon', name='[SUBATHON CORE] - Control - Cancel', enabled=False, sources=7, permitted_groups=['Moderators']),
        make_command('666fa3d3-54e0-43a2-9d5b-7f3c08eeef5c', '!subathonPause', group='[sbot_subathon] Subathon', name='[SUBATHON CORE] - Control - Pause', enabled=False, sources=7, permitted_groups=['Moderators']),
        make_command('abb6a99c-7e13-4e0a-80af-ddf7ae95e867', '!subathonResume', group='[sbot_subathon] Subathon', name='[SUBATHON CORE] - Control - Resume', enabled=False, sources=7, permitted_groups=['Moderators']),
        make_command('266c67b9-7388-4485-84b8-bea8f9320e53', '!subathonAdd', group='[sbot_subathon] Subathon', name='[SUBATHON CORE] - Control - Add Time', enabled=False, sources=7, permitted_groups=['Moderators']),
        make_command('6af4f983-a87f-4b7f-baa2-9d43b5452b8e', '!subathonElapsed', group='[sbot_subathon] Subathon', name='[SUBATHON CORE] - Info - Elapsed', enabled=False, sources=7),
        make_command('64481644-614f-4e13-8a54-ecf1e0069ff5', '!subathonRemaining', group='[sbot_subathon] Subathon', name='[SUBATHON CORE] - Info - Remaining', enabled=False, sources=7),
        make_command('86a50317-cdfa-43dc-bcfc-ce5585f802ab', '!subathonRemove', group='[sbot_subathon] Subathon', name='[SUBATHON CORE] - Control - Remove', enabled=False, sources=7, permitted_groups=['Moderators']),
        make_command('f4b8c9d2-3e1a-4c7b-9a21-8e5d6f7a1c01', '!subathonUpdate', group='[sbot_subathon] Subathon', name='[SUBATHON CORE] - Control - Update', enabled=False, sources=7, permitted_groups=['Moderators']),
        make_command('f4b8c9d2-3e1a-4c7b-9a21-8e5d6f7a1c02', '!subathonGetUpdate', group='[sbot_subathon] Subathon', name='[SUBATHON CORE] - Control - GetUpdate', enabled=False, sources=7, permitted_groups=['Moderators']),
    ]

    timers = [
        make_timer('0a442148-d595-4289-9c26-1afccc9152cf', '[Subathon] - Timer - Core', interval=1, repeat=True, enabled=False, random_interval=False, upper_interval=0, lines=0, counter=0),
    ]

    queues = [

    ]

    actions = [
        make_action(
            action_id='66394e95-0c16-4960-bcb3-229718877be1',
            name='[Subathon] - Core - Main Engine',
            group='[sbot_subathon] Subathon - Core',
            collapsed_groups=['5f12364a-efd8-44c2-8891-cdede60a00ae'],
            sub_actions=[
                make_group(
                    'Loading settings & language', '#FF0000', '5f12364a-efd8-44c2-8891-cdede60a00ae', 0,
                    sub_actions=[
                        make_run_action('f4b8c9d2-3e1a-4c7b-9a21-8e5d6f7a1b01', '602eb637-049d-53ca-aeba-8ef7f5fc3a86', 0, parent_id='5f12364a-efd8-44c2-8891-cdede60a00ae'),
                        make_run_action('964bf456-1b66-4612-aadc-41a330303fcd', '28205715-24ec-4435-9826-8616f8f65296', 1, parent_id='5f12364a-efd8-44c2-8891-cdede60a00ae'),
                    ],
                ),
                make_group(
                    'Code - Do not touch', '#FF0000', 'ca19ba96-ea07-4088-9625-d9eb884680ba', 1,
                    sub_actions=[
                        make_core_csharp(name='Subathon Core', bytecode_b64=bytecode_b64, guid='63aa9013-2509-404c-a200-f8e98173f7c7', parent_id='ca19ba96-ea07-4088-9625-d9eb884680ba'),
                    ],
                ),
            ],
        ),
        make_action(
            action_id='f4b8c9d2-3e1a-4c7b-9a21-8e5d6f7a1b09',
            name='[Subathon] - Settings GUI - Open GUI',
            group='[sbot_subathon] Subathon - Settings GUI',
            triggers=[
                make_test_trigger('f4b8c9d2-3e1a-4c7b-9a21-8e5d6f7a1b10', include_variables=False),
            ],
            sub_actions=[
                {
                    'executeCodeId': '63aa9013-2509-404c-a200-f8e98173f7c7',
                    'method': 'OpenSettingsGui',
                    'runOnUiThread': False,
                    'saveResultToVariable': False,
                    'saveToVariable': None,
                    'id': 'f4b8c9d2-3e1a-4c7b-9a21-8e5d6f7a1b11',
                    'weight': 0.0,
                    'type': 99998,
                    'parentId': None,
                    'enabled': True,
                    'index': 0,
                    'subActionId': '63aa9013-2509-404c-a200-f8e98173f7c7',
                },
            ],
        ),
        make_action(
            action_id='964bf456-1b66-4612-aadc-41a330303fcd',
            name='[Subathon] - Settings GUI - Legacy Language',
            group='[sbot_subathon] Subathon - Settings GUI',
            sub_actions=[
                make_comment('Available Built-in Languages: custom, de (German), en (English), es (Spanish), fr (French), pt-br (Portuguese), tr (Turkish), nl (Dutch), pl (Polish)', '#80FF00', 'f32b25a2-3974-5c44-8d4b-391db48d15cf', 0),
                make_set_arg('subathonLanguage', 'de', 'a63ca848-2d68-5cba-9b0a-4caf627c5105', 1, auto_type=True),
                make_group(
                    "Custom Language: Only applies when %subathonLanguage% is set to 'custom'", '#00FFFF', 'ba2797a7-770d-4ddd-8b22-c06f3f5d778c', 2,
                    sub_actions=[
                        make_group(
                            '1. Time Units', '#00BFFF', '383eaf45-900e-59f5-8edb-1642f69893d1', 0,
                            sub_actions=[
                                make_set_arg('langDays', 'Tage', '51df0e13-9912-4a7a-afb7-9deac7bf875b', 0, auto_type=True, parent_id='383eaf45-900e-59f5-8edb-1642f69893d1'),
                                make_set_arg('langHours', 'Stunden', '9eee22df-3c84-48db-8f52-92b5470570c6', 1, auto_type=True, parent_id='383eaf45-900e-59f5-8edb-1642f69893d1'),
                                make_set_arg('langMinutes', 'Minuten', '152bcee1-5676-44c8-9a83-6475f08df175', 2, auto_type=True, parent_id='383eaf45-900e-59f5-8edb-1642f69893d1'),
                                make_set_arg('langSeconds', 'Sekunden', '542f2909-e60d-4dd6-b77b-ffd97677e86a', 3, auto_type=True, parent_id='383eaf45-900e-59f5-8edb-1642f69893d1'),
                            ],
                            parent_id='ba2797a7-770d-4ddd-8b22-c06f3f5d778c',
                        ),
                        make_group(
                            '2. Control & Status', '#FFD700', '05d4dc71-9ac8-5626-b86f-48360e25881c', 1,
                            sub_actions=[
                                make_set_arg('langMsgStartExists', '⚠️ Ein Subathon ist bereits aktiv! Bitte !subathonStart innerhalb von 30s erneut eingeben, um ihn zu überschreiben.', '3d5160fa-6d83-4c99-8d06-74bf18a34063', 0, auto_type=True, parent_id='05d4dc71-9ac8-5626-b86f-48360e25881c'),
                                make_set_arg('langMsgStartSuccess', '✅ Subathon gestartet mit einer Startzeit von %time%!', '2ceff6e1-ed87-4faf-a6d0-c42611ceadc1', 1, auto_type=True, parent_id='05d4dc71-9ac8-5626-b86f-48360e25881c'),
                                make_set_arg('langMsgStartZero', '✅ Subathon gestartet! (Startzeit: 0 – Nutze !subathonAdd um Zeit hinzuzufügen)', '3fad9dbd-0dbf-4f70-a5e9-aebf8f05eb06', 2, auto_type=True, parent_id='05d4dc71-9ac8-5626-b86f-48360e25881c'),
                                make_set_arg('langMsgPause', '⏸️ Subathon pausiert.', 'a409ca97-4d64-4254-bc51-09e69a628c23', 3, auto_type=True, parent_id='05d4dc71-9ac8-5626-b86f-48360e25881c'),
                                make_set_arg('langMsgResume', '▶️ Subathon fortgesetzt!', 'f29c701e-d005-40a1-87b2-4cb44a4d2f1d', 4, auto_type=True, parent_id='05d4dc71-9ac8-5626-b86f-48360e25881c'),
                                make_set_arg('langMsgCancelConfirm', '⚠️ Bitte !subathonCancel innerhalb von 30s erneut eingeben, um den Subathon unwiderruflich abzubrechen.', '83cedc64-f923-499b-bf07-5f659101c4ec', 5, auto_type=True, parent_id='05d4dc71-9ac8-5626-b86f-48360e25881c'),
                                make_set_arg('langMsgCancelSuccess', '❌ Subathon wurde abgebrochen.', '81134491-1788-460d-b565-12e52c438f2c', 6, auto_type=True, parent_id='05d4dc71-9ac8-5626-b86f-48360e25881c'),
                                make_set_arg('langMsgEnded', '🎉 Der Subathon ist beendet!', '7b59cf47-73a3-42c0-a8f3-b3e17acd6330', 7, auto_type=True, parent_id='05d4dc71-9ac8-5626-b86f-48360e25881c'),
                                make_set_arg('langMsgTimeAdded', '⏳ Zeit hinzugefügt: %time%.', '51d795ae-88c5-4599-b915-adbb2dc96359', 8, auto_type=True, parent_id='05d4dc71-9ac8-5626-b86f-48360e25881c'),
                                make_set_arg('langMsgTimeRemoved', '⏳ Zeit abgezogen: %time%.', '46cb9265-1365-4e12-ab01-6c56fad22ac0', 9, auto_type=True, parent_id='05d4dc71-9ac8-5626-b86f-48360e25881c'),
                                make_set_arg('langMsgInvalidFormat', '❌ Ungültiges Zeitformat. Bitte d, h, m, s verwenden (z. B. 1h30m, 5d12h, 300s).', '7295c283-0053-46f8-b994-58d5f7b0a306', 10, auto_type=True, parent_id='05d4dc71-9ac8-5626-b86f-48360e25881c'),
                                make_set_arg('langMsgNotRunning', 'ℹ️ Es läuft aktuell kein Subathon.', 'aaffa4c9-081b-51f6-90b1-5efed1d5d406', 11, auto_type=True, parent_id='05d4dc71-9ac8-5626-b86f-48360e25881c'),
                                make_set_arg('langMsgNotPaused', 'ℹ️ Der Subathon ist aktuell nicht pausiert.', '9cc10009-01a3-56da-9ab9-3d9789fab5de', 12, auto_type=True, parent_id='05d4dc71-9ac8-5626-b86f-48360e25881c'),
                                make_set_arg('langMsgAlreadyPaused', 'ℹ️ Der Subathon ist bereits pausiert.', '5c347c99-d202-5cca-8ed1-c5f75b89d895', 13, auto_type=True, parent_id='05d4dc71-9ac8-5626-b86f-48360e25881c'),
                                make_set_arg('langMsgPermissionDenied', '❌ %user%, du hast keine Berechtigung für diesen Subathon-Befehl! (Nur Moderatoren/Broadcaster)', '57604c9e-37ff-5f10-86e5-590e146130b9', 14, auto_type=True, parent_id='05d4dc71-9ac8-5626-b86f-48360e25881c'),
                            ],
                            parent_id='ba2797a7-770d-4ddd-8b22-c06f3f5d778c',
                        ),
                        make_group(
                            '3. Info Commands', '#7CFC00', 'a9260fb1-98e4-58d3-a04c-0ae679826fea', 2,
                            sub_actions=[
                                make_set_arg('langMsgElapsed', '⏱️ Vergangene Zeit: %elapsed%', '2c87e522-8753-419c-af6c-851b2672e7c2', 0, auto_type=True, parent_id='a9260fb1-98e4-58d3-a04c-0ae679826fea'),
                                make_set_arg('langMsgRemaining', '⏳ Verbleibende Zeit: %remaining%', '87d29131-f389-415e-864a-8356c8dfd278', 1, auto_type=True, parent_id='a9260fb1-98e4-58d3-a04c-0ae679826fea'),
                                make_set_arg('langMsgProgress', '📊 Fortschritt: %elapsed% von %total%', '6b088a12-719e-4286-b2a4-5d1db9b331d4', 2, auto_type=True, parent_id='a9260fb1-98e4-58d3-a04c-0ae679826fea'),
                            ],
                            parent_id='ba2797a7-770d-4ddd-8b22-c06f3f5d778c',
                        ),
                        make_group(
                            '4. Update System', '#DA70D6', '7487a10e-03f9-5f46-8116-da26386bfd62', 3,
                            sub_actions=[
                                make_set_arg('langMsgUpdateAvailable', '🔔 Subathon-Update verfügbar! Aktuell: v%currentVersion% → Neu: v%latestVersion% | %url%', '239b24ef-864b-58c8-95cb-f84157a7e21b', 0, auto_type=True, parent_id='7487a10e-03f9-5f46-8116-da26386bfd62'),
                                make_set_arg('langMsgUpdateUpToDate', '✅ Subathon Core ist auf dem neuesten Stand (v%currentVersion%).', '5edefc7c-72a4-5e5f-aa54-4659e13dcb5d', 1, auto_type=True, parent_id='7487a10e-03f9-5f46-8116-da26386bfd62'),
                                make_set_arg('langMsgUpdateCheckFailed', '⚠️ Update-Prüfung fehlgeschlagen (aktuell: v%currentVersion%). Details im Streamer.bot-Log.', 'b37badf9-c8a2-5e40-bcc8-63be54ff9556', 2, auto_type=True, parent_id='7487a10e-03f9-5f46-8116-da26386bfd62'),
                                make_set_arg('langMsgUpdateDenied', '❌ %user%, du hast keine Berechtigung, den Update-Check auszuführen! (Nur Moderatoren/Broadcaster)', '4bd37c33-96ca-5c67-acb8-3aeebf5e8182', 3, auto_type=True, parent_id='7487a10e-03f9-5f46-8116-da26386bfd62'),
                                make_set_arg('langMsgUpdateDownloadSuccess', '📦 Update v%latestVersion% gespeichert (%filePath%) & in die Zwischenablage kopiert! In Streamer.bot: Import → Strg+V → Import.', 'c2d69a9d-ad03-5be6-a129-5dcabaf2b055', 4, auto_type=True, parent_id='7487a10e-03f9-5f46-8116-da26386bfd62'),
                                make_set_arg('langMsgUpdateDownloadFileOnly', '📦 Update v%latestVersion% gespeichert unter: %filePath% (Inhalt kopieren → Streamer.bot → Import).', '0260ed68-0796-5486-8272-22928fcce1d0', 5, auto_type=True, parent_id='7487a10e-03f9-5f46-8116-da26386bfd62'),
                                make_set_arg('langMsgUpdateDownloadFailed', '❌ Download von Update v%latestVersion% fehlgeschlagen. Details im Streamer.bot-Log.', '22b0f74e-476b-5ed8-9fd0-1d7e18e5792d', 6, auto_type=True, parent_id='7487a10e-03f9-5f46-8116-da26386bfd62'),
                                make_set_arg('langMsgUpdateDownloadDenied', '❌ %user%, nur der Broadcaster darf das Update herunterladen!', 'a824cf89-6d2e-5602-adfd-928ece53f2fa', 7, auto_type=True, parent_id='7487a10e-03f9-5f46-8116-da26386bfd62'),
                            ],
                            parent_id='ba2797a7-770d-4ddd-8b22-c06f3f5d778c',
                        ),
                    ],
                ),
            ],
        ),
        make_action(
            action_id='f4b8c9d2-3e1a-4c7b-9a21-8e5d6f7a1b01',
            name='[Subathon] - Settings GUI - Legacy Config',
            group='[sbot_subathon] Subathon - Settings GUI',
            sub_actions=[
                make_group(
                    'Subathon Configuration', '#00FFFF', 'fbb18a42-a415-5846-aaba-92493938e224', 0,
                    sub_actions=[
                        make_set_arg('subathonTimerId', '0a442148-d595-4289-9c26-1afccc9152cf', '261f784f-127d-5f46-984d-f7ac9f9c18cf', 0, auto_type=True, parent_id='fbb18a42-a415-5846-aaba-92493938e224'),
                        make_set_arg('subathonCheckForUpdates', True, 'b7e86901-55f2-5571-b878-93edaa928db3', 1, auto_type=True, parent_id='fbb18a42-a415-5846-aaba-92493938e224'),
                        make_set_arg('subathonUpdateNotifyChat', True, 'f5209b9b-0a11-5399-896f-d8f613f9a98f', 2, auto_type=True, parent_id='fbb18a42-a415-5846-aaba-92493938e224'),
                    ],
                ),
            ],
        ),
        make_action(
            action_id='804844ce-65e1-40b4-8714-f5b7145f3dc7',
            name='[Subathon] - Control - Start',
            group='[sbot_subathon] Subathon - Control',
            triggers=[
                make_command_trigger('6d7ded1b-a278-4b4c-8f41-69f263ef4e6f', '2b19080f-4741-4e12-a4c9-217758c2f624'),
            ],
            sub_actions=[
                make_group(
                    'Loading settings & language', '#FF0000', '274ee159-7fed-4b8a-bdb7-c4f27df680a0', 0,
                    sub_actions=[
                        make_run_action('f4b8c9d2-3e1a-4c7b-9a21-8e5d6f7a1b01', '00840b66-4617-52d6-bfcc-d25719c2ef41', 0, parent_id='274ee159-7fed-4b8a-bdb7-c4f27df680a0'),
                        make_run_action('964bf456-1b66-4612-aadc-41a330303fcd', '6d788d3b-df1d-43b8-b957-ae32622ef612', 1, parent_id='274ee159-7fed-4b8a-bdb7-c4f27df680a0'),
                    ],
                ),
                make_exec_method('StartSubathon', '9611b271-e1a0-497e-ad56-b56ea1f61766', 1),
            ],
        ),
        make_action(
            action_id='04907829-e6b6-4f54-8539-b7d3e9dfa398',
            name='[Subathon] - Core - Timer Trigger',
            group='[sbot_subathon] Subathon - Core',
            exclude_from_history=True,
            triggers=[
                make_timer_trigger('0a442148-d595-4289-9c26-1afccc9152cf', '2e02e208-cb10-4bef-9237-35418abc5130'),
            ],
            sub_actions=[
                make_exec_method('UpdateVariables', '68cc7504-0abe-454f-aa26-768b24fb8696', 0),
            ],
        ),
        make_action(
            action_id='0ca8780b-3812-4d83-afb3-de11e3b42abf',
            name='[Subathon] - Info - Progress',
            group='[sbot_subathon] Subathon - Info',
            triggers=[
                make_command_trigger('44702999-74dd-4710-b370-0e1e50087d8c', '38159d30-40d8-46f3-a4f7-b6d245ac04cb'),
            ],
            sub_actions=[
                make_group(
                    'Loading language settings', '#FF0000', 'fe2d3822-4ad3-4318-83b8-32efc92a981f', 0,
                    sub_actions=[
                        make_run_action('964bf456-1b66-4612-aadc-41a330303fcd', '2e5cac84-5467-4e6d-aece-439d9e146b76', 0, parent_id='fe2d3822-4ad3-4318-83b8-32efc92a981f'),
                    ],
                ),
                make_exec_method('ShowProgress', 'bde003cf-25e4-4b99-b471-ad15b312d01b', 1),
            ],
        ),
        make_action(
            action_id='c658eb47-a71d-40c7-82db-cc10ccaa7274',
            name='[Subathon] - Control - Cancel',
            group='[sbot_subathon] Subathon - Control',
            collapsed_groups=['7877a0bc-4b35-48a5-9af0-196770d8718b'],
            triggers=[
                make_command_trigger('0fe76c79-9e0d-4f7c-9a3f-db612916b3e8', 'a10863bc-f87d-45e8-95b9-24ddbe0c4e0b'),
            ],
            sub_actions=[
                make_group(
                    'Loading language settings', '#FF0000', '7877a0bc-4b35-48a5-9af0-196770d8718b', 0,
                    sub_actions=[
                        make_run_action('964bf456-1b66-4612-aadc-41a330303fcd', 'd04c6f4d-fac1-4039-bed1-525cc1f1e4d8', 0, parent_id='7877a0bc-4b35-48a5-9af0-196770d8718b'),
                    ],
                ),
                make_exec_method('CancelSubathon', '795b9111-5d93-4c46-91ec-f437b2954bb3', 1),
            ],
        ),
        make_action(
            action_id='881dbe90-9ae1-417b-b630-1dc50fce5674',
            name='[Subathon] - Control - Pause',
            group='[sbot_subathon] Subathon - Control',
            triggers=[
                make_command_trigger('666fa3d3-54e0-43a2-9d5b-7f3c08eeef5c', '8c1851ed-2b30-405a-9957-fc239ef1fba4'),
            ],
            sub_actions=[
                make_group(
                    'Loading language settings', '#FF0000', 'ab6edd90-5324-48ed-9f45-cd3d5c2295b5', 0,
                    sub_actions=[
                        make_run_action('964bf456-1b66-4612-aadc-41a330303fcd', '698bc0d6-fc09-41bd-9c13-8a5843d05369', 0, parent_id='ab6edd90-5324-48ed-9f45-cd3d5c2295b5'),
                    ],
                ),
                make_exec_method('PauseSubathon', '46781510-6740-4f2f-a072-072dd67ec2f7', 1),
            ],
        ),
        make_action(
            action_id='0cc2f842-99a9-4a03-b106-abea6bfd74d9',
            name='[Subathon] - Control - Resume',
            group='[sbot_subathon] Subathon - Control',
            collapsed_groups=['7b48e8c6-351c-4399-ab4e-8568ff1713d7'],
            triggers=[
                make_command_trigger('abb6a99c-7e13-4e0a-80af-ddf7ae95e867', 'df038c79-30cd-441b-8033-87613d84bd2f'),
            ],
            sub_actions=[
                make_group(
                    'Loading language settings', '#FF0000', '7b48e8c6-351c-4399-ab4e-8568ff1713d7', 0,
                    sub_actions=[
                        make_run_action('964bf456-1b66-4612-aadc-41a330303fcd', '06b9bcba-3e9a-453a-b76e-46000747b75b', 0, parent_id='7b48e8c6-351c-4399-ab4e-8568ff1713d7'),
                    ],
                ),
                make_exec_method('ResumeSubathon', 'ab427c3b-8b1d-4cb8-84a8-99e68fe4c0cc', 1),
            ],
        ),
        make_action(
            action_id='96ead90c-4344-4359-8438-d85c0257a4a1',
            name='[Subathon] - Control - Add Time (Chat Manual)',
            group='[sbot_subathon] Subathon - Control',
            collapsed_groups=['9a65db8c-5db7-40df-8804-6465935b9043'],
            triggers=[
                make_command_trigger('266c67b9-7388-4485-84b8-bea8f9320e53', '1f8dd424-f40a-4ee1-826c-3b8792762d8e'),
            ],
            sub_actions=[
                make_group(
                    'Infos (Example: !subathonAdd (ignore the %))', '#80FF00', 'c98b0a1f-fe4c-4db9-bb64-bedbec42d09e', 0,
                    sub_actions=[
                        make_set_arg('!subathonAdd 1h', '(adds 1 hour)', 'e5a43546-941f-4314-b8b5-28925748099a', 0, auto_type=True, parent_id='c98b0a1f-fe4c-4db9-bb64-bedbec42d09e', enabled=False),
                        make_set_arg('!subathonAdd 30m', '(adds 30 minutes)', '1488fae0-bd50-44ff-99cb-cc308f6f2a76', 1, auto_type=True, parent_id='c98b0a1f-fe4c-4db9-bb64-bedbec42d09e', enabled=False),
                        make_set_arg('!subathonAdd 1h30m', '(adds 1 hour and 30 minutes)', '1d5427df-4b12-4279-9286-8a9b220a5329', 2, auto_type=True, parent_id='c98b0a1f-fe4c-4db9-bb64-bedbec42d09e', enabled=False),
                        make_set_arg('!subathonAdd 5d12h', '(adds 5 days and 12 hours)', 'eb97ddc7-afa4-478d-9c75-12b0e29e8622', 3, auto_type=True, parent_id='c98b0a1f-fe4c-4db9-bb64-bedbec42d09e', enabled=False),
                        make_set_arg('!subathonAdd 300s', '(adds 300 seconds)', 'eaebf16d-1901-4d8b-a254-2b4f1c6f0035', 4, auto_type=True, parent_id='c98b0a1f-fe4c-4db9-bb64-bedbec42d09e', enabled=False),
                    ],
                ),
                make_group(
                    'Loading language settings', '#FF0000', '9a65db8c-5db7-40df-8804-6465935b9043', 1,
                    sub_actions=[
                        make_run_action('964bf456-1b66-4612-aadc-41a330303fcd', '612560a2-0149-4568-80c9-1fd89402e5a2', 0, parent_id='9a65db8c-5db7-40df-8804-6465935b9043'),
                    ],
                ),
                make_exec_method('AddTime', '97a15bec-cfd4-4535-9499-fe6df5c737bf', 2),
            ],
        ),
        make_action(
            action_id='340ed247-befe-4414-ba95-b6a74eded042',
            name='[Subathon] - Info - Elapsed',
            group='[sbot_subathon] Subathon - Info',
            collapsed_groups=['80a0d95b-c294-4a70-9ebe-974fbadbdea4'],
            triggers=[
                make_command_trigger('6af4f983-a87f-4b7f-baa2-9d43b5452b8e', 'c6e5c1d7-6299-4816-922a-ead9366dc729'),
            ],
            sub_actions=[
                make_group(
                    'Loading language settings', '#FF0000', '80a0d95b-c294-4a70-9ebe-974fbadbdea4', 0,
                    sub_actions=[
                        make_run_action('964bf456-1b66-4612-aadc-41a330303fcd', '11c689a6-96db-4839-8392-ad3769304fde', 0, parent_id='80a0d95b-c294-4a70-9ebe-974fbadbdea4'),
                    ],
                ),
                make_exec_method('ShowElapsed', 'd1f16504-1b79-4d10-adba-222fad72b6db', 1),
            ],
        ),
        make_action(
            action_id='3fe708d7-3111-4e51-8220-b11ce274c4bc',
            name='[Subathon] - Info - Remaining',
            group='[sbot_subathon] Subathon - Info',
            collapsed_groups=['9873e294-ad81-49b8-936c-f3a880206bd5', '47d60ced-26d6-41bf-b892-4382037cd50b'],
            triggers=[
                make_command_trigger('64481644-614f-4e13-8a54-ecf1e0069ff5', '19be2435-32c6-48cb-9b23-a7a79b39d5b5'),
            ],
            sub_actions=[
                make_group(
                    'Loading language settings', '#FF0000', '47d60ced-26d6-41bf-b892-4382037cd50b', 0,
                    sub_actions=[
                        make_run_action('964bf456-1b66-4612-aadc-41a330303fcd', '4f6e76d7-3e3a-4949-839c-3c27182aff48', 0, parent_id='47d60ced-26d6-41bf-b892-4382037cd50b'),
                    ],
                ),
                make_exec_method('ShowRemaining', '94cc89d6-b666-4eb6-a2d1-11e0bdd57e7b', 1),
            ],
        ),
        make_action(
            action_id='2559b6df-2069-4569-a7de-9251062b3f3f',
            name='[Subathon] - Add Time (Event + Chat Info)',
            group='[sbot_subathon] Subathon - Examples',
            enabled=False,
            collapsed_groups=['47287b16-b3f8-490c-923f-8545d00bbf8b'],
            triggers=[
                make_test_trigger('32911594-47e9-44ff-879c-c601e3094fd5', variables={}, enabled=False),
            ],
            sub_actions=[
                make_comment('⚠️ TRIGGER ERFORDERLICH: Gewünschte Events hinzufügen (z. B. Twitch -> Subscription / Gift Sub / Cheer / Follow / Channel Reward oder YouTube -> Super Chat / Membership)! (Wird bei import.sb Overwrite zurückgesetzt)', '#F59E0B', 'e7a10906-8c2f-4d1a-9b3e-100900000001', 0),
                make_group(
                    '[SUBATHON CORE] Add Time with Chat Message', '#00FFFF', '3e5f2009-dae5-4a53-949d-04da343e25c0', 1,
                    sub_actions=[
                        make_set_arg('addTimeAmount', '5m', '8c98d415-ea5d-4b04-aebe-05b165e885d7', 0, auto_type=True, parent_id='3e5f2009-dae5-4a53-949d-04da343e25c0'),
                        make_exec_method('AddTime', 'e2a77dbc-4b48-492a-a7f6-c0f18c874df0', 1, parent_id='3e5f2009-dae5-4a53-949d-04da343e25c0'),
                    ],
                ),
            ],
        ),
        make_action(
            action_id='e7e0db77-2661-47f8-aa16-a478cdba3fa4',
            name='[Subathon] - Add Time (Event + Silent)',
            group='[sbot_subathon] Subathon - Examples',
            enabled=False,
            collapsed_groups=['325426f2-7c6b-48e1-81d1-6bbea6c2228c', '75fad29d-b87a-4aeb-a96a-db58f4b4b318'],
            triggers=[
                make_test_trigger('f9f2095f-9730-4b4f-8d9c-f6cf30723975', variables={}, enabled=False),
            ],
            sub_actions=[
                make_comment('⚠️ TRIGGER ERFORDERLICH: Gewünschte Events hinzufügen, die Zeit ohne Chat-Nachricht addieren sollen! (Wird bei import.sb Overwrite zurückgesetzt)', '#F59E0B', 'e7a10906-8c2f-4d1a-9b3e-100900000002', 0),
                make_group(
                    '[SUBATHON CORE] Add Time without Chat Message', '#00FFFF', '75fad29d-b87a-4aeb-a96a-db58f4b4b318', 1,
                    sub_actions=[
                        make_set_arg('silentAdd', True, 'c9b43c71-f907-4751-a437-fafe117cc118', 0, auto_type=True, parent_id='75fad29d-b87a-4aeb-a96a-db58f4b4b318'),
                        make_set_arg('addTimeAmount', '5m', '0c8e19f0-1071-4050-a664-ecf707a2ec97', 1, auto_type=True, parent_id='75fad29d-b87a-4aeb-a96a-db58f4b4b318'),
                        make_exec_method('AddTime', '94388964-97bb-49aa-82a2-733bd5aa7f6f', 2, parent_id='75fad29d-b87a-4aeb-a96a-db58f4b4b318'),
                    ],
                ),
            ],
        ),
        make_action(
            action_id='77fcbc19-5658-4369-b7b6-c2346125d5f7',
            name='[Subathon] - Control - Remove Time (Chat Manual)',
            group='[sbot_subathon] Subathon - Control',
            collapsed_groups=['c98b0a1f-fe4c-4db9-bb64-bedbec42d09e', '9a65db8c-5db7-40df-8804-6465935b9043'],
            triggers=[
                make_command_trigger('86a50317-cdfa-43dc-bcfc-ce5585f802ab', 'ddb3522a-45bc-41f2-96ad-cf156a0c42b5'),
            ],
            sub_actions=[
                make_group(
                    'Infos (Example: !subathonRemove (ignore the %))', '#80FF00', 'f478bd04-be1b-4c99-bb44-ada4554487ed', 0,
                    sub_actions=[
                        make_set_arg('!subathonRemove 1h', '(removes 1 hour)', '0086ce9d-b1d8-4ea7-83dc-3eb67e1d5da0', 0, auto_type=True, parent_id='f478bd04-be1b-4c99-bb44-ada4554487ed', enabled=False),
                        make_set_arg('!subathonRemove 30m', '(removes 30 minutes)', 'cd11518e-7b31-4a74-9e21-55ff674a43f4', 1, auto_type=True, parent_id='f478bd04-be1b-4c99-bb44-ada4554487ed', enabled=False),
                        make_set_arg('!subathonRemove 1h30m', '(removes 1 hour and 30 minutes)', 'c8575b9d-451d-41b4-aebe-8857084fa1f7', 2, auto_type=True, parent_id='f478bd04-be1b-4c99-bb44-ada4554487ed', enabled=False),
                        make_set_arg('!subathonRemove 5d12h', '(removes 5 days and 12 hours)', '472fdb7b-06b3-4ed9-b874-38325009a35f', 3, auto_type=True, parent_id='f478bd04-be1b-4c99-bb44-ada4554487ed', enabled=False),
                        make_set_arg('!subathonRemove 300s', '(removes 300 seconds)', '03e05ff7-5da5-4537-8579-9b1ea1e2e6c4', 4, auto_type=True, parent_id='f478bd04-be1b-4c99-bb44-ada4554487ed', enabled=False),
                    ],
                ),
                make_group(
                    'Loading language settings', '#FF0000', '0610dff8-413f-4733-ba82-0053389795bd', 1,
                    sub_actions=[
                        make_run_action('964bf456-1b66-4612-aadc-41a330303fcd', '5cdbb761-5b4f-4966-97d5-1b77641c18a2', 0, parent_id='0610dff8-413f-4733-ba82-0053389795bd'),
                    ],
                ),
                make_exec_method('RemoveTime', '0cb1b1c8-002a-4b26-b327-8c8b0b685983', 2),
            ],
        ),
        make_action(
            action_id='9eaa29b4-7a31-4219-82ea-d2ad3ecdb573',
            name='[Subathon] - Remove Time (Event + Chat Info)',
            group='[sbot_subathon] Subathon - Examples',
            enabled=False,
            collapsed_groups=['47287b16-b3f8-490c-923f-8545d00bbf8b', 'ec317cdb-d79a-4bb4-aa27-cef5cabf0958', '8b15c592-55cf-49b7-81ab-76f11d1358b0'],
            triggers=[
                make_test_trigger('6c88b80e-707f-4e45-ac95-60b3bdb63c75', variables={}, enabled=False),
            ],
            sub_actions=[
                make_comment('⚠️ TRIGGER ERFORDERLICH: Gewünschte Events hinzufügen (z. B. Twitch -> Channel Reward -> Reward Redemption zum Zeit-Abziehen mit Chat-Info)! (Wird bei import.sb Overwrite zurückgesetzt)', '#F59E0B', 'e7a10906-8c2f-4d1a-9b3e-100900000003', 0),
                make_group(
                    '[SUBATHON CORE] Remove Time with Chat Message', '#00FFFF', '8b15c592-55cf-49b7-81ab-76f11d1358b0', 1,
                    sub_actions=[
                        make_set_arg('removeTimeAmount', '5m', 'f2c15387-242c-4db2-9771-36e64db02358', 0, auto_type=True, parent_id='8b15c592-55cf-49b7-81ab-76f11d1358b0'),
                        make_exec_method('RemoveTime', '5b63a0e7-644d-4d32-b847-d4d8f96866fd', 1, parent_id='8b15c592-55cf-49b7-81ab-76f11d1358b0'),
                    ],
                ),
            ],
        ),
        make_action(
            action_id='48a99926-fab8-4df5-a21c-6c51de134ae1',
            name='[Subathon] - Remove Time (Event + Silent)',
            group='[sbot_subathon] Subathon - Examples',
            enabled=False,
            collapsed_groups=['325426f2-7c6b-48e1-81d1-6bbea6c2228c', '75fad29d-b87a-4aeb-a96a-db58f4b4b318', '2c55d2df-add5-4237-859b-d7702efdcd70'],
            triggers=[
                make_test_trigger('3c0d7714-7b70-47aa-9b5d-ac7f33003a19', variables={}, enabled=False),
            ],
            sub_actions=[
                make_comment('⚠️ TRIGGER ERFORDERLICH: Gewünschte Events hinzufügen, die Zeit ohne Chat-Nachricht abziehen sollen! (Wird bei import.sb Overwrite zurückgesetzt)', '#F59E0B', 'e7a10906-8c2f-4d1a-9b3e-100900000004', 0),
                make_group(
                    '[SUBATHON CORE] Remove Time without Chat Message', '#00FFFF', 'bb692ff2-f821-4b5a-b598-0a898008fd24', 1,
                    sub_actions=[
                        make_set_arg('silentRemove', True, '630213b0-5dd6-48c6-a5bb-67bce9babb86', 0, auto_type=True, parent_id='bb692ff2-f821-4b5a-b598-0a898008fd24'),
                        make_set_arg('removeTimeAmount', '5m', '5d75c587-c094-49a0-a6de-578e723e5896', 1, auto_type=True, parent_id='bb692ff2-f821-4b5a-b598-0a898008fd24'),
                        make_exec_method('RemoveTime', '38c9da26-b583-4e2b-9347-c1a29408a35c', 2, parent_id='bb692ff2-f821-4b5a-b598-0a898008fd24'),
                    ],
                ),
            ],
        ),
        make_action(
            action_id='f4b8c9d2-3e1a-4c7b-9a21-8e5d6f7a1b02',
            name='[Subathon] - Core - Update Check (!subathonUpdate)',
            group='[sbot_subathon] Subathon - Core',
            triggers=[
                make_command_trigger('f4b8c9d2-3e1a-4c7b-9a21-8e5d6f7a1c01', '175181fa-ab85-55c6-af5d-8eeed8d379ed'),
            ],
            sub_actions=[
                make_group(
                    'Loading settings & language', '#FF0000', 'd651e988-8ac0-5cee-a559-999c75dfe471', 0,
                    sub_actions=[
                        make_run_action('f4b8c9d2-3e1a-4c7b-9a21-8e5d6f7a1b01', '388b7567-8a0f-54b2-96dc-afcf02bd2ce7', 0, parent_id='d651e988-8ac0-5cee-a559-999c75dfe471'),
                        make_run_action('964bf456-1b66-4612-aadc-41a330303fcd', 'fb114b8e-1ad4-57ec-a41e-479a6640e7c3', 1, parent_id='d651e988-8ac0-5cee-a559-999c75dfe471'),
                    ],
                ),
                make_exec_method('CheckUpdateManual', '9237d270-5d35-52a6-9c10-b50ff4059bc2', 1),
            ],
        ),
        make_action(
            action_id='f4b8c9d2-3e1a-4c7b-9a21-8e5d6f7a1b03',
            name='[Subathon] - Core - Update Download (!subathonGetUpdate)',
            group='[sbot_subathon] Subathon - Core',
            triggers=[
                make_command_trigger('f4b8c9d2-3e1a-4c7b-9a21-8e5d6f7a1c02', 'a208cdad-bddb-585e-9b8a-e74878a92d57'),
            ],
            sub_actions=[
                make_group(
                    'Loading settings & language', '#FF0000', '06b310b2-bf55-5b7e-a200-7eae59508dfb', 0,
                    sub_actions=[
                        make_run_action('f4b8c9d2-3e1a-4c7b-9a21-8e5d6f7a1b01', '388b7567-8a0f-54b2-96dc-afcf02bd2ce7', 0, parent_id='06b310b2-bf55-5b7e-a200-7eae59508dfb'),
                        make_run_action('964bf456-1b66-4612-aadc-41a330303fcd', 'fb114b8e-1ad4-57ec-a41e-479a6640e7c3', 1, parent_id='06b310b2-bf55-5b7e-a200-7eae59508dfb'),
                    ],
                ),
                make_exec_method('DownloadUpdate', 'b0a92c16-34b8-5052-b07f-57e3c9b136c1', 1),
            ],
        ),
    ]

    update_core_action = (
    make_action(
        action_id='66394e95-0c16-4960-bcb3-229718877be1',
        name='[Subathon] - Core - Main Engine',
        group='[sbot_subathon] Subathon - Core',
        collapsed_groups=['5f12364a-efd8-44c2-8891-cdede60a00ae'],
        sub_actions=[
            make_group(
                'Loading settings & language', '#FF0000', '5f12364a-efd8-44c2-8891-cdede60a00ae', 0,
                sub_actions=[],
            ),
            make_group(
                'Code - Do not touch', '#FF0000', 'ca19ba96-ea07-4088-9625-d9eb884680ba', 1,
                sub_actions=[
                    make_core_csharp(name='Subathon Core', bytecode_b64=bytecode_b64, guid='63aa9013-2509-404c-a200-f8e98173f7c7', parent_id='ca19ba96-ea07-4088-9625-d9eb884680ba'),
                ],
            ),
        ],
    )
    )

    full_import = {
        "meta": {
            'name': 'Subathon Core',
            'author': 'NEoShadow02',
            "version": version,
            'description': 'Multilingual Subathon Core for Streamer.bot (8 Languages + Custom, GitHub Update Checker & 1-Click Download)',
            'autoRunAction': None,
            'minimumVersion': None,
        },
        "data": {
            "actions": actions,
            "queues": queues,
            "commands": commands,
            "websocketServers": [],
            "websocketClients": [],
            "timers": timers,
        },
        "version": 24,
        "exportedFrom": '1.0.7',
        "minimumVersion": '1.0.0-alpha.1',
    }

    safe_update = {
        "meta": {
            'name': 'Subathon Core',
            'author': 'NEoShadow02',
            "version": version,
            'description': 'Multilingual Subathon Core for Streamer.bot (8 Languages + Custom, GitHub Update Checker & 1-Click Download) (Safe Core-Update)',
            'autoRunAction': None,
            'minimumVersion': None,
        },
        "data": {
            "actions": [update_core_action],
            "queues": [],
            "commands": [],
            "websocketServers": [],
            "websocketClients": [],
            "timers": [],
        },
        "version": 24,
        "exportedFrom": '1.0.7',
        "minimumVersion": '1.0.0-alpha.1',
    }

    return full_import, safe_update


def encode_sb(obj: dict) -> str:
    json_bytes = json.dumps(obj, separators=(",", ":"), ensure_ascii=False).encode("utf-8")
    payload = b"SBAE" + gzip.compress(json_bytes, compresslevel=9, mtime=0)
    sb_string = base64.b64encode(payload).decode("ascii")
    if not sb_string.startswith("U0JBRR+LCAAAAAAA"):
        raise AssertionError("Encoded .sb string does not start with deterministic SBAE GZip header!")
    return sb_string


def decode_sb(sb_string: str) -> dict:
    raw = base64.b64decode(sb_string.strip())
    if raw[:4] != b"SBAE":
        raise ValueError("Missing SBAE magic header")
    return json.loads(gzip.decompress(raw[4:]).decode("utf-8"))


def scan_forbidden_secrets(text: str, label: str) -> None:
    for pat in FORBIDDEN_SECRET_PATTERNS:
        if re.search(pat, text):
            raise AssertionError(f"Forbidden pattern '{pat}' found in {label}!")


def verify_main_cs_xaml(main_cs_text: str) -> None:
    assert not re.search(r"^\s*using\s+System\.Windows\.Shapes\s*;", main_cs_text, re.MULTILINE), (
        "main.cs must NOT contain 'using System.Windows.Shapes;' (CS0104 Path collision)"
    )
    m_xaml = re.search(r'@"(<Window\b[\s\S]*?</Window>)"', main_cs_text)
    if m_xaml is None:
        return
    xaml_text = m_xaml.group(1).replace('""', '"')
    root = ET.fromstring(xaml_text)

    x_ns = "{http://schemas.microsoft.com/winfx/2006/xaml}"
    defined_keys = {e.attrib[f"{x_ns}Key"] for e in root.iter() if f"{x_ns}Key" in e.attrib}
    defined_names = {e.attrib[f"{x_ns}Name"] for e in root.iter() if f"{x_ns}Name" in e.attrib}
    refs = {
        r
        for e in root.iter()
        for v in e.attrib.values()
        for r in re.findall(r"\{StaticResource\s+([A-Za-z0-9_]+)\}", v)
    }
    missing_keys = sorted(refs - defined_keys)
    assert not missing_keys, f"Undefined StaticResource(s) in XAML: {missing_keys}"

    find_names = set(re.findall(r'\.FindName\(\s*"([^"]+)"\s*\)', main_cs_text))
    missing_names = sorted(find_names - defined_names)
    assert not missing_names, f"FindName() calls missing in XAML: {missing_names}"


def find_csharp_subactions(subs: list) -> list:
    found = []
    for s in subs:
        if s.get("type") == 99999:
            found.append(s)
        if s.get("subActions"):
            found.extend(find_csharp_subactions(s["subActions"]))
    return found


def verify_package(sb_path: pathlib.Path, expected_main_bytes: bytes, expected_version: str, is_update: bool) -> str:
    sb_text = sb_path.read_text(encoding="ascii").strip()
    assert sb_text.startswith("U0JBRR+LCAAAAAAA"), f"{sb_path}: invalid SBAE+GZip header"
    obj = decode_sb(sb_text)

    assert obj.get("version") == 24, f"{sb_path}: root version must be 24"
    assert obj.get("exportedFrom") == "1.0.7", f"{sb_path}: exportedFrom must be 1.0.7"
    assert obj.get("minimumVersion") == "1.0.0-alpha.1", f"{sb_path}: minimumVersion missing"
    assert obj["meta"]["version"] == expected_version, f"{sb_path}: meta.version mismatch"

    actions = obj["data"]["actions"]
    commands = obj["data"]["commands"]
    timers = obj["data"]["timers"]

    if is_update:
        assert len(actions) == 1, "update.sb must contain ONLY the Core Engine action"
        assert len(commands) == 0 and len(timers) == 0, "update.sb must not contain commands or timers"

    for a in actions:
        assert isinstance(a.get("collapsedGroups"), list), f"{sb_path}: action '{a.get('name')}' missing collapsedGroups[]"

    core = [a for a in actions if a["id"] == CORE_ACTION_ID]
    assert len(core) == 1, f"{sb_path}: missing core action GUID {CORE_ACTION_ID}"
    cs_subs = find_csharp_subactions(core[0]["subActions"])
    assert len(cs_subs) == 1 and cs_subs[0]["id"] == CORE_CSHARP_SUBACTION_ID, f"{sb_path}: core C# subaction GUID mismatch"
    assert cs_subs[0].get("references") == PORTABLE_REFERENCES, f"{sb_path}: references mismatch"

    embedded_bytes = base64.b64decode(cs_subs[0]["byteCode"])
    assert embedded_bytes == expected_main_bytes, f"{sb_path}: byteCode does not match main.cs byte-for-byte!"

    obj_meta_only = json.loads(json.dumps(obj, ensure_ascii=False))
    for a in obj_meta_only["data"]["actions"]:
        for s in find_csharp_subactions(a.get("subActions", [])):
            s["byteCode"] = ""
    scan_forbidden_secrets(json.dumps(obj_meta_only, ensure_ascii=False), sb_path.name)

    if not is_update:
        action_ids = {a["id"] for a in actions}
        cmd_ids = {c["id"] for c in commands}
        timer_ids = {t["id"] for t in timers}

        def walk_subs(subs):
            for s in subs:
                if s.get("type") == 4:
                    assert s["actionId"] in action_ids, f"Broken RunAction target: {s['actionId']}"
                if s.get("type") == 99998:
                    assert s["executeCodeId"] == CORE_CSHARP_SUBACTION_ID, "Broken ExecuteCSharpMethod executeCodeId"
                if s.get("subActions"):
                    walk_subs(s["subActions"])

        for a in actions:
            walk_subs(a.get("subActions", []))
            for t in a.get("triggers", []):
                if t.get("type") == 401:
                    assert t["commandId"] in cmd_ids, f"Broken command trigger: {t['commandId']}"
                if t.get("type") == 701:
                    assert t["timerId"] in timer_ids, f"Broken timer trigger: {t['timerId']}"

    return sb_text


def verify_sha256sums() -> None:
    assert SHA256SUMS_PATH.exists(), "SHA256SUMS missing!"
    sums = {}
    for line in SHA256SUMS_PATH.read_text(encoding="utf-8").splitlines():
        line = line.strip()
        if not line:
            continue
        m = re.match(r"^([0-9a-f]{64})  (\S+)$", line)
        assert m is not None, f"Invalid SHA256SUMS line: {line}"
        sums[m.group(2)] = m.group(1)
    for path in (IMPORT_SB_PATH, UPDATE_SB_PATH):
        actual = hashlib.sha256(path.read_bytes()).hexdigest().lower()
        assert sums.get(path.name) == actual, f"SHA256 mismatch for {path.name}: {actual} != {sums.get(path.name)}"


def sync_catalog(version: str) -> None:
    if not CATALOG_JSON_PATH.exists() or not version:
        return
    data = json.loads(CATALOG_JSON_PATH.read_text(encoding="utf-8"))
    if data.get("version") != version:
        data["version"] = version
        CATALOG_JSON_PATH.write_text(
            json.dumps(data, indent=2, ensure_ascii=False) + "\n",
            encoding="utf-8",
            newline="\n",
        )
        print(f"[OK] Synced plugin.catalog.json version -> {version}")


def sync_readme_import_block(import_sb: str, version: str) -> None:
    if not README_PATH.exists():
        return
    readme = README_PATH.read_text(encoding="utf-8")
    marker_pat = re.compile(
        r"(<!--\s*IMPORT_SB_START\s*-->[\s\S]*?```[^\n]*\n)(.*?)(\n```[\s\S]*?<!--\s*IMPORT_SB_END\s*-->)",
        re.DOTALL,
    )
    if marker_pat.search(readme):
        updated = marker_pat.sub(lambda m: m.group(1) + import_sb + m.group(3), readme, count=1)
    else:
        details_pat = re.compile(r"(<details>.*?```text\s*\n)(U0JBRR[^\s`]+)(\s*\n```.*?</details>)", re.DOTALL)
        m = details_pat.search(readme)
        if not m:
            print("[WARN] README.md has no IMPORT_SB_START/END markers or <details> import block")
            return
        updated = readme[:m.start(2)] + import_sb + readme[m.end(2):]
    if updated != readme:
        README_PATH.write_text(updated, encoding="utf-8", newline="\n")
        print(f"[OK] Synced README.md inline import string (v{version}).")


def verify_readme_and_catalog(import_sb: str, version: str) -> None:
    if CATALOG_JSON_PATH.exists():
        data = json.loads(CATALOG_JSON_PATH.read_text(encoding="utf-8"))
        assert data.get("version") == version, (
            f"plugin.catalog.json version ({data.get('version')}) != ScriptVersion ({version})"
        )
    if README_PATH.exists():
        readme = README_PATH.read_text(encoding="utf-8")
        if "IMPORT_SB_START" in readme or "U0JBRR" in readme:
            assert import_sb in readme, "README.md inline import string is out of sync with import.sb!"


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument(
        "--verify",
        action="store_true",
        help="Verify import.sb, update.sb, SHA256SUMS, main.cs, XAML, plugin.catalog.json, and README.md",
    )
    args = parser.parse_args()

    main_cs_bytes = MAIN_CS_PATH.read_bytes()
    main_cs_text = main_cs_bytes.decode("utf-8")
    version = extract_script_version(main_cs_text)
    verify_main_cs_xaml(main_cs_text)

    if args.verify:
        import_sb = verify_package(IMPORT_SB_PATH, main_cs_bytes, version, is_update=False)
        verify_package(UPDATE_SB_PATH, main_cs_bytes, version, is_update=True)
        verify_sha256sums()
        verify_readme_and_catalog(import_sb, version)
        print(f"[OK] Verified import.sb, update.sb, SHA256SUMS, catalog, README, and main.cs (v{version}).")
        return 0

    full_obj, update_obj = build_export_objects(main_cs_bytes, version)
    import_sb = encode_sb(full_obj)
    update_sb = encode_sb(update_obj)

    IMPORT_SB_PATH.write_text(import_sb + "\n", encoding="ascii", newline="\n")
    UPDATE_SB_PATH.write_text(update_sb + "\n", encoding="ascii", newline="\n")

    import_sha = hashlib.sha256(IMPORT_SB_PATH.read_bytes()).hexdigest().lower()
    update_sha = hashlib.sha256(UPDATE_SB_PATH.read_bytes()).hexdigest().lower()
    SHA256SUMS_PATH.write_text(
        f"{import_sha}  import.sb\n{update_sha}  update.sb\n",
        encoding="ascii",
        newline="\n",
    )

    sync_catalog(version)
    sync_readme_import_block(import_sb, version)

    verify_package(IMPORT_SB_PATH, main_cs_bytes, version, is_update=False)
    verify_package(UPDATE_SB_PATH, main_cs_bytes, version, is_update=True)
    verify_sha256sums()
    verify_readme_and_catalog(import_sb, version)

    print(f"[OK] Generated & verified import.sb ({len(import_sb)} chars), update.sb ({len(update_sb)} chars), SHA256SUMS (v{version}).")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
