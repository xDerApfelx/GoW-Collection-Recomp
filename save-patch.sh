# Saves our changes to external/GoW-Ascension-Recomp as patches/ps3kit.patch, new files included.
cd "$(dirname "$0")" || exit 1
P=$PWD/patches/ps3kit.patch; cd external/GoW-Ascension-Recomp || exit 1
new=$(git ls-files -o --exclude-standard ps3kit)
[ -n "$new" ] && git add -N $new 2>/dev/null
git -c core.autocrlf=true diff --binary -- ps3kit > "$P"
[ -n "$new" ] && git reset -q $new
git apply --check -R "$P" && echo "Patch ok"
