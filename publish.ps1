# 배포용 단일 실행 파일을 만든다: publish\Dranslate.exe (.NET 설치 없이 돈다)
dotnet publish src\Dranslate\Dranslate.csproj -c Release -r win-x64 --self-contained `
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true `
    -o publish
