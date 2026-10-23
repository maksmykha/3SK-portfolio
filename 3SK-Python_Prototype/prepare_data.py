
from pathlib import Path
import pandas as pd
import numpy as np
import matplotlib.pyplot as plt
import umap
from sklearn.preprocessing import StandardScaler

# Verzeichnis in dem diese Datei ist
BASE_DIR = Path(__file__).resolve().parent

# Data-Ordner relativ zu dieser Datei
DATA_DIR = BASE_DIR / "Data"

audio_df = pd.read_csv(DATA_DIR / "audio_features.csv")
spectrum_df = pd.read_csv(DATA_DIR / "spectrum_bins.csv")

print(audio_df.shape)
print(spectrum_df.shape)

# Beide Datensätze anhand der Sample-ID zusammenführen
combined_df = audio_df.merge(
    spectrum_df,
    on="sample_id",
    validate="one_to_one"
)

# IDs behalten, aber nicht für UMAP verwenden
sample_ids = combined_df["sample_id"].to_numpy()
X = combined_df.drop(columns=["sample_id"]).to_numpy(dtype=np.float32)

print("Features:", X.shape)

# Features skalieren
X_scaled = StandardScaler().fit_transform(X)

# UMAP auf 2 Dimensionen reduzieren
reducer = umap.UMAP(
    n_components=2,
    n_neighbors=15,
    min_dist=0.1,
    random_state=42
)

coordinates = reducer.fit_transform(X_scaled)
print(coordinates.shape)

# Visualisierung mit UMAP
plt.figure(figsize=(10, 7))
plt.scatter(
    coordinates[:, 0],
    coordinates[:, 1],
    c=combined_df["90_120Hz"],
    cmap="viridis",
    s=25,
    alpha=0.7
)
plt.colorbar(label="90_120Hz")

plt.title("SimpleSampleSeaKing – UMAP(Test)")
plt.xlabel("UMAP 1")
plt.ylabel("UMAP 2")
plt.tight_layout()
plt.show()
