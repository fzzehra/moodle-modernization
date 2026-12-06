#!/bin/bash
set -euo pipefail
mkdir -p /tmp/work
cd /source
tar --exclude=.git --exclude=coverage --exclude=node_modules --exclude=bin --exclude=obj -cf - . | tar -xf - -C /tmp/work
cd /tmp/work
dotnet test tests/Moodle.IntegrationTests/Moodle.IntegrationTests.csproj -c Release --filter 'FullyQualifiedName~FileCrossProcessTests|FullyQualifiedName~FileDeleteBlobLockTests|FullyQualifiedName~FileUploadV2Tests|FullyQualifiedName~FileMaintenanceTests|FullyQualifiedName~FileEndpointTests|FullyQualifiedName~FilesPostgresTests|FullyQualifiedName~VirusScannerTests' --logger 'trx;LogFileName=file-integration.trx' --results-directory /results
dotnet test tests/Moodle.UnitTests/Moodle.UnitTests.csproj -c Release --filter 'FullyQualifiedName~UploadValidationTests|FullyQualifiedName~FileRetentionRulesTests|FullyQualifiedName~FileConsistencyTests|FullyQualifiedName~LocalDiskFileStoreTests|FullyQualifiedName~UserFilePolicyTests|FullyQualifiedName~CourseFilePolicyTests' --logger 'trx;LogFileName=file-unit.trx' --results-directory /results
