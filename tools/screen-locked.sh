#!/bin/bash
info=$(ioreg -n Root -d1 -a | plutil -p - 2>/dev/null)
if echo "$info" | grep -q '"IOConsoleLocked" => true'; then echo locked; exit 3; fi
if echo "$info" | grep -q '"CGSSessionScreenIsLocked" => true'; then echo locked; exit 3; fi
if echo "$info" | grep -q '"kCGSSessionOnConsoleKey" => false'; then echo locked; exit 3; fi
echo unlocked
exit 0
