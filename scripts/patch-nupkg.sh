#!/bin/bash

realpath() {
    [[ $1 = /* ]] && echo "$1" || echo "$PWD/${1#./}"
}

SCRIPTS_DIR="$( cd "$( dirname "${BASH_SOURCE[0]}" )" && pwd )"
SOLUTION_DIR=$(dirname "${SCRIPTS_DIR}")
CONFIGURATION="Release"
SYMBOLS_TARGET_NAME="netstandard2.0"
SYMTOOL_TARGET_NAME="net6.0"
TEMP_DIR="${SOLUTION_DIR}/temp"

source ${SOLUTION_DIR}/version.txt

# switch to solution root
cd ${SOLUTION_DIR}

NUPKG=$(find ${SOLUTION_DIR}/nupkg -name "Bugsee.${BUGSEE_PLUGIN_VERSION}.nupkg")
if [[ ! -f "$NUPKG" ]]; then
    echo "NuGet package not found. Please run 'scripts/build.sh' first and make sure it does not fail."
    exit 1
fi

mkdir -p "${TEMP_DIR}"
cp -Rf "${SOLUTION_DIR}/nuget/" "${TEMP_DIR}/"

# clear any previous build artifacts
rm -rf "${TEMP_DIR}/tasks"

# create tasks dir (where DLL files are put)
mkdir "${TEMP_DIR}/tasks"

# Copy binaries and remove PDBs
#cp -Rf "${SOLUTION_DIR}/bintools/" "${TEMP_DIR}/tasks/bintools/"
for file in ${SOLUTION_DIR}/Bugsee.Symbols/bin/${CONFIGURATION}/${SYMBOLS_TARGET_NAME}/Bugsee.Symbols.*; do cp "$file" "${TEMP_DIR}/tasks/"; done
for file in ${SOLUTION_DIR}/Bugsee.Symbols/bin/${CONFIGURATION}/${SYMBOLS_TARGET_NAME}/Mono.Cecil.*; do cp "$file" "${TEMP_DIR}/tasks/"; done
for file in ${SOLUTION_DIR}/Bugsee.Symbols/bin/${CONFIGURATION}/${SYMBOLS_TARGET_NAME}/Newtonsoft.*; do cp "$file" "${TEMP_DIR}/tasks/"; done
for file in ${SOLUTION_DIR}/Bugsee.Symbols.Tool/bin/${CONFIGURATION}/${SYMTOOL_TARGET_NAME}/symtool.*; do cp "$file" "${TEMP_DIR}/tasks/"; done
find "${TEMP_DIR}/tasks/" -name "*.pdb" -type f -exec rm -drf "{}" > /dev/null \;


# update NuGet package
cd "${TEMP_DIR}"
zip -ur $NUPKG ./
cd ..

# Remove our copied assemblies
rm -rf "${TEMP_DIR}"

# return to the solution directory
cd ${SOLUTION_DIR}
