#!/bin/sh
# Phone-layout previews (Android work, 2026-12-06): every menu + a duel in the --phone window (1600x720 = a 20:9 phone,
# canvas 1600x720), saved to game/samples_shots/android/phone/. Usage: game/tools/phone_shots.sh [Scene ...]
G="/c/Users/norma/tools/godot/Godot_v4.7.2-stable_mono_win64/Godot_v4.7.2-stable_mono_win64_console.exe"
cd "$(dirname "$0")/../Godot" || exit 1
OUT="../samples_shots/android/phone"
S="${*:-MainMenu DuelModes DuelSetup DeckSelect DeckBuilder CardList RivalSelect Options Achievements Replays ChallengeSelect Tournament Gauntlet LanModes PackDraft Results SideDeck DeckUnlock}"
for s in $S; do
  if [ "$s" = Duel ]; then
    timeout 60 "$G" --path . res://ui/field/DuelField.tscn -- --phone --demo --lang=en $EXTRA --fieldshot="$OUT/Duel.png" --delay=9 >/dev/null 2>&1
  else
    timeout 40 "$G" --path . "res://ui/$s.tscn" -- --phone --lang=en --shot="$OUT/$s.png" >/dev/null 2>&1
  fi
  [ -f "$OUT/$s.png" ] && echo "ok $s" || echo "FAIL $s"
done
