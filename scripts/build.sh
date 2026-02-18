#!/usr/bin/env bash


echo "Initializing..."

realpath() {
    [[ $1 = /* ]] && echo "$1" || echo "$PWD/${1#./}"
}

SCRIPTS_DIR="$( cd "$( dirname "${BASH_SOURCE[0]}" )" && pwd )"
SOLUTION_DIR=$(realpath "${SCRIPTS_DIR}/../")
CONFIGURATION="Release"
source ${SOLUTION_DIR}/version.txt
BUGSEE_PLUGIN_BUILD=`git rev-parse --short HEAD`
GIT_RESET=false


while getopts "cia" flag
do
    case "${flag}" in
        c) GIT_RESET=true;;
    esac
done


# switch to solution root
cd ${SOLUTION_DIR}


echo "Cleaning..."

if [[ "$GIT_RESET" == true ]]; then
    # clean all
    git reset --hard HEAD
    git clean -fdx
fi

# remove any existing "bin" and "obj" folders within all existing projects
find . \( -name "bin" -or -name "obj" \) -type d -exec rm -drf "{}" &> /dev/null \;



echo "Setting versions..."

if [[ "$OSTYPE" == "darwin"* ]]; then
    sed -i "" -e "s/BUGSEE_PLUGIN_VERSION/${BUGSEE_PLUGIN_VERSION}/g; s/BUGSEE_PLUGIN_BUILD/${BUGSEE_PLUGIN_BUILD}/g; s/BUGSEE_IOS_VERSION/${IOS_VERSION}/g; s/BUGSEE_ANDROID_VERSION/${ANDROID_VERSION}/g;" ${SOLUTION_DIR}/Bugsee/Internals/Versions.cs
else
    sed -e "s/BUGSEE_PLUGIN_VERSION/${BUGSEE_PLUGIN_VERSION}/g; s/BUGSEE_PLUGIN_BUILD/${BUGSEE_PLUGIN_BUILD}/g; s/BUGSEE_IOS_VERSION/${IOS_VERSION}/g; s/BUGSEE_ANDROID_VERSION/${ANDROID_VERSION}/g;" -i ${SOLUTION_DIR}/Bugsee/Internals/Versions.cs
fi



echo "Restoring dependencies..."

rm -rf "${SOLUTION_DIR}/dependencies/dynamic"
mkdir -p "${SOLUTION_DIR}/dependencies/dynamic/ios"
mkdir -p "${SOLUTION_DIR}/dependencies/dynamic/android"

# Create temp dir to store downloaded native libs
mkdir -p temp
cd temp

# Fetch and replace native iOS lib
curl -sSL http://download.bugsee.com/sdk/ios/dynamic/Bugsee-${IOS_VERSION}.xcframework.zip > Bugsee.zip
unzip Bugsee.zip > /dev/null
ditto Bugsee.xcframework "${SOLUTION_DIR}/dependencies/dynamic/ios/Bugsee.xcframework"

# Fetch and replace native Android lib
curl -sSL https://search.maven.org/remotecontent?filepath=com/bugsee/bugsee-android/${ANDROID_VERSION}/bugsee-android-${ANDROID_VERSION}.aar > ${SOLUTION_DIR}/dependencies/dynamic/android/bugsee-android.aar

# Update native Android libs (this causes .so files duplication!)
# mkdir -p ./android-aar
# cd ./android-aar
# unzip ${SOLUTION_DIR}/dependencies/dynamic/android/bugsee-android.aar > /dev/null
# cp -Rf ./jni/* ${SOLUTION_DIR}/Bugsee.Android.Bindings/Jars/libs/
# cd ..

cd ..
rm -rf temp > /dev/null

# Restore any lost packages
dotnet restore "${SOLUTION_DIR}/Bugsee.sln"



echo "Starting build..."

# build our SDK
dotnet build "${SOLUTION_DIR}/Bugsee.sln" -c ${CONFIGURATION} --no-incremental /p:Version=${BUGSEE_PLUGIN_VERSION}



echo "Building symbol tools..."

dotnet publish "${SOLUTION_DIR}/Bugsee.Symbols.Tool/Bugsee.Symbols.Tool.csproj" -c ${CONFIGURATION}



echo "Creating NuGet package..."

# create *.nupkg file
dotnet pack "${SOLUTION_DIR}/Bugsee.sln" -c ${CONFIGURATION} --no-build -o "${SOLUTION_DIR}/nupkg" /p:Version=${BUGSEE_PLUGIN_VERSION}



echo "Patching NuGet package..."

# patch resulting NuGet package
sh ${SOLUTION_DIR}/scripts/patch-nupkg.sh > /dev/null

echo "Done!"
