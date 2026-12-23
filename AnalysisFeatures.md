# Audio analysis features

This guide describes the five audio analysis features currently available in
the project, their inputs, parameters, and result layouts. Each operation
returns a `FeatureResult` with a feature identity, the parameters used, and a
`double[]` of result values.

## At a glance

| Feature | Input | Main parameters | Result length |
|---|---|---|---:|
| [Short-time Fourier transform](#short-time-fourier-transform-stft) | Raw audio and sample-rate metadata | `TemporalResolution`, `FrequencyResolution` | `TemporalResolution * FrequencyResolution` |
| [Discrete wavelet transform](#discrete-wavelet-transform-dwt) | Raw audio and sample-rate metadata | `SegmentResolution`, `AveragedSegmentsCount` | `(2^SegmentResolution - 1) * AveragedSegmentsCount` |
| [Amplitude profile discretization](#amplitude-profile-discretization) | Raw audio | `TemporalResolution` | `TemporalResolution` |
| [Dominant pitch detection](#dominant-pitch-detection) | Raw audio and sample-rate metadata | `NumberOfDominantPitches` | `NumberOfDominantPitches` |
| [Numeric transient assessment](#numeric-transient-assessment) | Amplitude profile | `ApproximationDegree` | `ApproximationDegree` |

The first four features operate directly on raw audio. Numeric transient
assessment consumes the output of amplitude profile discretization. All
resolution/count parameters must be nonzero. Features that use raw-audio
metadata require a nonzero sample rate.

## Short-time Fourier transform (STFT)

[`ShortTimeFourierTransform`](src/analysis/audio_features/ShortTimeFourierTransform.cs)
summarizes audible-frequency content over time.

- `TemporalResolution` divides the samples into consecutive, near-equal time
  segments. Any remainder samples go to earlier segments.
- `FrequencyResolution` divides the audible range into equally spaced Mel
  intervals. Mel spacing allocates narrower intervals at lower frequencies
  and wider intervals at higher frequencies.
- Within each segment, the real signal is represented by Fourier-series
  cosine and sine coefficients. DC is excluded. Positive harmonics between
  20 Hz and 20 kHz are included, including the range endpoints; an even-length
  segment's Nyquist coefficient is handled once.
- A harmonic contributes the absolute cosine coefficient plus the absolute
  sine coefficient to its Mel interval. Internal interval boundaries belong
  to the higher-frequency interval. Each interval's accumulated value is
  divided by its width in Hz.
- Results are flattened in time-major order: all frequency intervals for the
  first time segment, followed by those for the next segment. Empty segments
  and intervals without contributions contain zero.

The result length is `TemporalResolution * FrequencyResolution`. The
frequency intervals and values for a segment occupy a contiguous block.

## Discrete wavelet transform (DWT)

[`DiscreteWaveletTransform`](src/analysis/audio_features/DiscreteWaveletTransform.cs)
summarizes signal energy at multiple time-frequency scales using an
orthonormal Haar (db1) wavelet.

- Raw audio is divided into snippets of `1 / MinAudibleHz` seconds (currently
  50 ms). Boundaries are calculated from the sample rate and rounded to the
  nearest sample; a trailing partial snippet is zero-padded.
- Each Haar pair `(x0, x1)` produces a low-pass coefficient
  `(x0 + x1) / sqrt(2)` and a detail coefficient `(x0 - x1) / sqrt(2)`.
  Unmatched samples are paired with zero; the resulting low-pass energy is
  retained, while a surplus detail coefficient from that padding is not
  assigned to a time cell.
- Each result cell contains the sum of squared coefficients assigned to its
  time-frequency region. Cells are ordered from coarsest to finest scale, and
  left to right within each scale. At resolution `R`, there are
  `1 + 2 + 4 + ... + 2^(R-1)`, or `2^R - 1`, cells per snippet.
- Detail coefficients are assigned to contiguous chronological cell groups;
  any remainder goes to earlier cells.
- `AveragedSegmentsCount` divides the chronological snippet sequence into
  contiguous groups. Any extra snippet goes to an earlier group. The
  corresponding cell energies are averaged arithmetically within each group.
  Requested groups with no snippets remain zero.

The result length is `(2^SegmentResolution - 1) * AveragedSegmentsCount`.
Results are group-major: each group's cells form a contiguous coarse-to-fine
block. The frequency-band labels sometimes used to illustrate a Haar tree are
approximate; the transform is defined by the coefficient decomposition and
cell grouping described above. `SegmentResolution` is limited to 32, and the
requested result must fit in an array.

## Amplitude profile discretization

[`AmplitudeProfileDiscretization`](src/analysis/audio_features/AmplitudeProfileDiscretization.cs)
reduces raw audio to a chronological profile of mean absolute amplitudes.

- `TemporalResolution` sets the number of contiguous groups and the output
  length.
- Samples are divided as evenly as possible, with remainder samples assigned
  to earlier groups.
- Each non-empty group returns the mean of the absolute values of its samples.
  Groups with no samples return zero.
- Sample-rate metadata is not used by this feature.

This feature provides the input profile used by numeric transient
assessment.

## Dominant pitch detection

[`DominantPitchDetection`](src/analysis/audio_features/DominantPitchDetection.cs)
returns the frequencies of the strongest eligible spectral components.

- `NumberOfDominantPitches` sets the number of output slots.
- A forward FFT is calculated over the complete raw signal. Candidate
  frequencies come from positive-frequency bins; DC, Nyquist, and
  zero-magnitude bins are excluded.
- Candidates are ranked by descending FFT magnitude. Equal-magnitude
  candidates are ordered by ascending frequency.
- Frequencies are returned in Hz. If fewer eligible candidates exist than
  requested, the remaining slots are zero. Empty or silent input therefore
  produces zero-valued slots.

The sample rate is used to convert FFT bins to Hz and must be provided as
nonzero raw-audio metadata.

## Numeric transient assessment

[`NumericTransientAssessment`](src/analysis/audio_features/NumericTransientAssessment.cs)
fits a polynomial to the values of an amplitude profile.

- `ApproximationDegree` is the requested number of coefficients, not the
  polynomial's highest exponent. A value `K` requests powers `x^0` through
  `x^(K-1)`.
- Profile positions are mapped evenly across `[-1, 1]`, including both
  endpoints. A one-point profile uses `x = 0`.
- Coefficients are calculated by least-squares fitting and returned in
  ascending-power order, with the constant coefficient first.
- The output always has `ApproximationDegree` values. If the profile has fewer
  points than requested coefficients, the fit uses up to one coefficient per
  point and unused higher coefficients are zero-filled. An empty profile
  returns all zeros.

The result length is `ApproximationDegree`.

## Automated tests

The analysis features are covered by xUnit tests, including input groups,
expected results, setup instructions, and the GitHub Actions workflow. See
[the test guide](test/README.md).

## Implementation references

- [`FeatureTemplate`](src/analysis/FeatureTemplate.cs) contains the configured
  analysis parameters.
- [`AudioKnowledge`](src/analysis/audio_utilities/AudioKnowledge.cs) defines
  the audible-frequency bounds used by the transforms.
- [`MelScaleHandler`](src/analysis/audio_utilities/MelScalaHandler.cs) provides
  the Mel-frequency conversion and interval calculations used by STFT.
