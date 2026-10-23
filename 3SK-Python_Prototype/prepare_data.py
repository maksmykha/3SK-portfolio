from pathlib import Path
import pandas as pd
import numpy as np

# Verzeichnis in dem diese Datei ist finden
BASE_DIR = Path(__file__).resolve().parent

# Data-Ordner relativ zu dieser Datei
DATA_DIR = BASE_DIR / "Data"

audio_df = pd.read_csv(DATA_DIR / "audio_features.csv")
spectrum_df = pd.read_csv(DATA_DIR / "spectrum_bins.csv")


audio_vectors = audio_df.select_dtypes(include=np.number).to_numpy(dtype=np.float32)
spectrum_vectors = spectrum_df.select_dtypes(include=np.number).to_numpy(dtype=np.float32)

print(audio_vectors.shape)
print(spectrum_vectors.shape)