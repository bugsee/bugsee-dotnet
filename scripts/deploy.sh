#!/bin/bash

export PATH=$PATH:/usr/local/bin

OUTPUT_ENDPOINT="download.bugsee.com/sdk/dotnet"

realpath() {
    [[ $1 = /* ]] && echo "$1" || echo "$PWD/${1#./}"
}

SCRIPTS_DIR="$( cd "$( dirname "${BASH_SOURCE[0]}" )" && pwd )"
SOLUTION_DIR=$(realpath "${SCRIPTS_DIR}/../")
NUGET_DIR="${SOLUTION_DIR}/Bugsee/nupkg/"

# switch to directory where NUPKG file is located
cd ${NUGET_DIR}

# get the file name of the generated NUPKG (it must be the only NUPKG file)
NUGET_FILE="$(find . -name '*.nupkg' | head -n 1)"

if [ ${RELEASE-false} == true ]
then
	# Run the following command to udpate NuGet CLI to the latest version
	# nuget update -self

	# check whether we have the API key
	if [ -z "$1" ]
	then
		echo "No API key provided! Script will now terminate."
		exit 1;
	fi

	# PROD: push NUPKG to the public repository
	nuget push *.nupkg $1 -Verbosity detailed -Source https://api.nuget.org/v3/index.json -NonInteractive
else
	for file in *.nupkg;
		do
			# DEV: upload NUPKG to our cloud storage
			FILE_NAME=$(basename -- "$file")
			aws s3 --profile production cp --acl public-read "$NUGET_FILE" s3://${OUTPUT_ENDPOINT}/${FILE_NAME}
		done
fi