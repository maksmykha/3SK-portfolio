from numpy import int32, int16
import numpy as np
from scipy.io import wavfile
sample_rate, data = wavfile.read("[808] - Bite.wav")

if(data.shape[1] == 1):
    print("File is mono")

if (data.shape[1] == 2):
    print("File is stereo")
    left_channel = data[:, 0]
    right_channel = data[:, 1]

    #Grundton bestimmen: fft auf nur einem Kanal
    fft_data = np.fft.rfft(left_channel)
    frequencies = np.fft.rfftfreq(len(left_channel), d=1 / sample_rate)

    #Index des höchsten Wertes und höchsten Wert bestimmen
    dominant_freq_idx = np.argmax(np.abs(fft_data))
    dominant_freq = frequencies[dominant_freq_idx]

    print("Dominant Freq: ", dominant_freq)


duration = len(data) / sample_rate
print(f"Duration: {duration} seconds")

#Normalisieren(nur nötig, wenn Datatype nicht float 32 ist:
if data.dtype == int16:
    normalized_data = data / 32768.0
elif data.dtype == int32:
    normalized_data = data / 2147483648.0
else:
    normalized_data = data

print(data.dtype)
from numpy import int32, int16
import numpy as np
from scipy.io import wavfile
sample_rate, data = wavfile.read("[808] - Bite.wav")

if(data.shape[1] == 1):
    print("File is mono")

if (data.shape[1] == 2):
    print("File is stereo")
    left_channel = data[:, 0]
    right_channel = data[:, 1]

    #Grundton bestimmen: fft auf nur einem Kanal
    fft_data = np.fft.rfft(left_channel)
    frequencies = np.fft.rfftfreq(len(left_channel), d=1 / sample_rate)

    #Index des höchsten Wertes und höchsten Wert bestimmen
    dominant_freq_idx = np.argmax(np.abs(fft_data))
    dominant_freq = frequencies[dominant_freq_idx]

    print("Dominant Freq: ", dominant_freq)


duration = len(data) / sample_rate
print(f"Duration: {duration} seconds")

#Normalisieren(nur nötig, wenn Datatype nicht float 32 ist:
if data.dtype == int16:
    normalized_data = data / 32768.0
elif data.dtype == int32:
    normalized_data = data / 2147483648.0
else:
    normalized_data = data

print(data.dtype)
