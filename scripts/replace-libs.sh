#!/bin/bash

SCRIPTS_DIR="$( cd "$( dirname "${BASH_SOURCE[0]}" )" && pwd )"
SOLUTION_DIR="${SCRIPTS_DIR}/../"

# switch to solution root
cd ${SOLUTION_DIR}


source ${SOLUTION_DIR}/version.txt


# Create temp dir to store downloaded native libs
rm -rf temp > /dev/null
mkdir -p temp
cd temp

rm -rf "${SOLUTION_DIR}/dependencies/dynamic"
mkdir -p "${SOLUTION_DIR}/dependencies/dynamic/ios"
mkdir -p "${SOLUTION_DIR}/dependencies/dynamic/android"

# Fetch and replace native iOS lib
curl -sSL http://download.bugsee.com/sdk/ios/dynamic/Bugsee-${IOS_VERSION}.xcframework.zip > Bugsee.zip
unzip Bugsee.zip > /dev/null
ditto Bugsee.xcframework "${SOLUTION_DIR}/dependencies/dynamic/ios/Bugsee.xcframework"

# Fetch and replace native Android lib
curl -sSL https://search.maven.org/remotecontent?filepath=com/bugsee/bugsee-android/${ANDROID_VERSION}/bugsee-android-${ANDROID_VERSION}.aar > ${SOLUTION_DIR}/dependencies/dynamic/android/bugsee-android.aar

# Update native Android libs
mkdir -p ./android-aar
cd ./android-aar
unzip ${SOLUTION_DIR}/dependencies/dynamic/android/bugsee-android.aar > /dev/null
cp -Rf ./jni/* ${SOLUTION_DIR}/Bugsee.Android.Bindings/Jars/libs/
cd ..

cd ..
rm -rf temp

