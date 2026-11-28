# The Dalan agent in a container (AGT-18), for a NAS, a home server or a board that runs Docker.
# The agent file comes from this Dalan server, not from a registry; only the small base image does.
#   docker build -t dalan __DALAN_URL__/agent.Dockerfile
#   docker run --rm -v dalan:/data dalan login <key> --server <tunnel address>
#   docker run -d --name dalan --restart unless-stopped --network host -v dalan:/data dalan http 3000 --name mysite
FROM debian:stable-slim
ARG TARGETARCH
RUN apt-get update && apt-get install -y --no-install-recommends ca-certificates && rm -rf /var/lib/apt/lists/*
ADD --chmod=755 __DALAN_URL__/downloads/dalan-linux-${TARGETARCH} /usr/local/bin/dalan
ENV DALAN_CONFIG=/data/dalan.json
VOLUME /data
ENTRYPOINT ["dalan"]
