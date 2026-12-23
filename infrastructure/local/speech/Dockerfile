FROM python:3.12-slim-bookworm
RUN apt-get update && apt-get install -y --no-install-recommends espeak-ng ffmpeg libgomp1 \
    && rm -rf /var/lib/apt/lists/* \
    && pip install --no-cache-dir faster-whisper==1.2.1 Flask==3.1.3 gunicorn==23.0.0 rapidfuzz==3.14.3
ARG MODEL=base
ENV HF_HUB_DISABLE_XET=1 HF_HUB_DISABLE_TELEMETRY=1
RUN python -c "from faster_whisper.utils import download_model; import sys; download_model(sys.argv[1], output_dir='/model')" "$MODEL"
ENV HF_HUB_OFFLINE=1
WORKDIR /service
COPY server.py .
USER 65534
CMD ["gunicorn", "--bind", "0.0.0.0:8000", "--timeout", "90", "server:app"]
