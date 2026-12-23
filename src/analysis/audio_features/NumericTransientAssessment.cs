using MathNet.Numerics.LinearAlgebra.Double;

namespace _3SK.ANALYSIS;

public class NumericTransientAssessment : IAudioFeature
{
    public static FeatureResult Analyze(FeatureResult input, IFeatureParameter parameter)
    {
        if(input.ResultOfFeature != GetInput())
        {
            throw new ArgumentException($"The provided input is from {input.ResultOfFeature} and not from {GetInput()} as required");
        }

        if(parameter.GetType() != typeof(Parameter))
        {
            throw new ArgumentException($"The provided parameter are of type {parameter.GetType()} and not {typeof(Parameter)} as required");
        }

        var myParameter = (Parameter)parameter;
        uint resultDimension = myParameter.GetResultDimension();
        if(resultDimension > (uint)Array.MaxLength)
        {
            throw new ArgumentOutOfRangeException(nameof(parameter), "The requested result is too large to represent as an array.");
        }

        var amplitudeProfile = input.ResultValues;
        var resultValues = new double[(int)resultDimension];
        // Das Amplitudenprofil liegt auf der normierten Zeitachse von −1 bis 1. Die Spalten der Matrix
        // sind Potenzen dieser Positionen. Der QR-Ausgleich liefert die Polynomkoeffizienten,
        // beginnend mit dem konstanten Anteil. Bei wenigen Messpunkten bleiben überzählige Koeffizienten null.
        int fittedCoefficientCount = Math.Min(amplitudeProfile.Length, resultValues.Length);
        if(fittedCoefficientCount > 0)
        {
            var designMatrix = DenseMatrix.Create(amplitudeProfile.Length, fittedCoefficientCount, 0);
            Parallel.For(0, amplitudeProfile.Length, AnalysisParallelism.Options, pointIndex =>
            {
                double x = amplitudeProfile.Length == 1
                    ? 0
                    : -1 + 2.0 * pointIndex / (amplitudeProfile.Length - 1);
                designMatrix[pointIndex, 0] = 1;
                for(int coefficientIndex = 1; coefficientIndex < fittedCoefficientCount; coefficientIndex++)
                {
                    designMatrix[pointIndex, coefficientIndex] =
                        designMatrix[pointIndex, coefficientIndex - 1] * x;
                }
            });

            var coefficients = designMatrix.QR().Solve(DenseVector.OfArray(amplitudeProfile));
            Array.Copy(coefficients.ToArray(), resultValues, fittedCoefficientCount);
        }

        return new FeatureResult()
        {
            ResultOfFeature = IAudioFeature.Enum.NumericTransientAssessment,

            CreatedWithParameters = parameter,

            ResultValues = resultValues,
        };
    }

    public static IAudioFeature.Enum GetIdentity() => IAudioFeature.Enum.NumericTransientAssessment;

    public static IAudioFeature.Enum GetInput() => IAudioFeature.Enum.AmplitudeProfileDiscretization;

    public class Parameter : IFeatureParameter
    {
        public required uint ApproximationDegree
        {
            get;
            init
            {
                ArgumentOutOfRangeException.ThrowIfZero(value);
                field = value;
            }
        }

        public IAudioFeature.Enum GetFeature() => GetIdentity();


        public uint GetResultDimension() => ApproximationDegree;
    }
}