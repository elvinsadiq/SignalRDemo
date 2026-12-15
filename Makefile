SOLUTION := SignalRApp/SignalRApp.sln
SERVER_PROJECT := SignalRApp/BlazorServer/BlazorServer.csproj
TEST_PROJECT := SignalRApp/SignalRApp.IntegrationTests/SignalRApp.IntegrationTests.csproj
CONFIG ?= Release
IMAGE ?= signalrdemo-server:local

.PHONY: restore build test run docker-build docker-run clean

restore:
	dotnet restore $(SOLUTION)

build:
	dotnet build $(SOLUTION) -c $(CONFIG) -warnaserror

test:
	dotnet test $(TEST_PROJECT) -c $(CONFIG)

run:
	dotnet run --project $(SERVER_PROJECT)

docker-build:
	docker build -t $(IMAGE) .

docker-run:
	docker run --rm -p 8080:8080 $(IMAGE)

clean:
	dotnet clean $(SOLUTION)
