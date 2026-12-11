FROM ubuntu:22.04

RUN apt-get update \
    && apt-get install -y --no-install-recommends ca-certificates \
    && rm -rf /var/lib/apt/lists/* \
    && useradd --create-home --uid 10001 game

WORKDIR /game
COPY --chown=game:game Builds/LinuxServer/ ./
RUN chmod +x ./MmoServer.x86_64

USER game
ENV PORT=7777 \
    BACKEND_URL=http://api:3000 \
    SERVER_SECRET=""

EXPOSE 7777/udp

ENTRYPOINT ["/bin/sh", "-c", "exec ./MmoServer.x86_64 -batchmode -nographics -logFile - -server -port \"$PORT\" -backend \"$BACKEND_URL\" -serverSecret \"$SERVER_SECRET\""]
