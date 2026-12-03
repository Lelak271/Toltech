using Toltech.App.Services;
using Toltech.App.ToltechCalculation.Resux.Models;
using Toltech.App.ToltechCalculation.Resux.DTO;

namespace Toltech.App.ToltechCalculation.Resux
{
    /// <summary>
    /// Statistical and arithmetic methods used for tolerance stack-up analysis.
    /// </summary>
    public enum ToleranceCalculationMethod
    {
        /// <summary>
        /// Arithmetic sum of all absolute tolerance contributions.
        /// Guarantees the worst-case variation.
        /// </summary>
        WorstCase,

        /// <summary>
        /// Root Sum Square method.
        /// Assumes independent tolerance contributors.
        /// </summary>
        RootSumSquare,

        /// <summary>
        /// Modified RSS using the Bender correction factor.
        /// Default correction factor: 1.5.
        /// </summary>
        ModifiedRssBender,

        /// <summary>
        /// Spotts modified RSS method.
        /// </summary>
        SpottsModifiedRss
    }

    public static class ToleranceStatistics
    {
        /// <summary>
        /// Calculates the total contributions of origin, intermediate,
        /// and extremity values from a collection of tolerance triplets.
        /// </summary>
        public static (double Ori, double Int, double Extr) Contribution(
            IEnumerable<ToleranceTriplet?> dofs,
            ToleranceCalculationMethod method = ToleranceCalculationMethod.WorstCase)
        {
            ArgumentNullException.ThrowIfNull(dofs);

            // Accumulate the individual tolerance contributions.
            double ori = 0d;
            double inter = 0d;
            double extr = 0d;

            foreach (var tol in dofs)
            {
                if (tol is null)
                    continue;

                double infl = tol.Infl;

                // Calculate the absolute contribution of each tolerance.
                double o = Math.Abs((tol.Origin?.Value ?? 0d) * infl);
                double i = Math.Abs((tol.Intermediate?.Value ?? 0d) * infl);
                double e = Math.Abs((tol.Extremity?.Value ?? 0d) * infl);

                ori += o;
                inter += i;
                extr += e;
            }

            // Apply the selected statistical method.
            return method switch
            {
                ToleranceCalculationMethod.WorstCase =>
                    (ori, inter, extr),

                ToleranceCalculationMethod.RootSumSquare =>
                    (
                        CalculateRss(dofs, x => x.Origin?.Value, x => x.Infl),
                        CalculateRss(dofs, x => x.Intermediate?.Value, x => x.Infl),
                        CalculateRss(dofs, x => x.Extremity?.Value, x => x.Infl)
                    ),

                ToleranceCalculationMethod.ModifiedRssBender =>
                    (
                        CalculateModifiedRss(ori),
                        CalculateModifiedRss(inter),
                        CalculateModifiedRss(extr)
                    ),

                _ => throw new ArgumentOutOfRangeException(nameof(method))
            };
        }

        /// <summary>
        /// Calculates the Root Sum Square of individual contributions.
        /// </summary>
        private static double CalculateRss(
            IEnumerable<ToleranceTriplet?> dofs,
            Func<ToleranceTriplet, double?> getTolerance,
            Func<ToleranceTriplet, double> getInfluence)
        {
            double sumSquares = 0d;

            foreach (var tol in dofs)
            {
                if (tol is null)
                    continue;

                double tolerance = getTolerance(tol) ?? 0d;
                double influence = getInfluence(tol);

                double contribution = tolerance * influence;

                sumSquares += contribution * contribution;
            }

            return Math.Sqrt(sumSquares);
        }

        /// <summary>
        /// Applies the Bender correction factor to an RSS result.
        /// </summary>
        private static double CalculateModifiedRss(double rss)
        {
            const double correctionFactor = 1.5d;

            return rss * correctionFactor;
        }
    }

    /// <summary>
    /// Provides static methods for calculating influence projections, evaluating contributions, and assessing linkage
    /// significance for tolerance analysis.    
    /// </summary>
    /// <remarks>Includes utilities for projecting influence vectors, aggregating contributions from tolerance
    /// triplets, and generating requirement results for specified directions.</remarks>
    public static class InfluenceCalculator
    {
        /// <summary>
        /// Calculates the scalar projection of an influence vector onto a direction vector.
        /// </summary>
        /// <returns>The projected influence value, or 0.0 if any parameter is NaN or the direction vector is zero.</returns>
        public static double ProjectInfluence(double inflX, double inflY, double inflZ,
                                       double dirU, double dirV, double dirW)
        {
            if (double.IsNaN(inflX) || double.IsNaN(inflY) || double.IsNaN(inflZ) ||
                double.IsNaN(dirU) || double.IsNaN(dirV) || double.IsNaN(dirW))
                return 0.0;

            double norm = Math.Sqrt(dirU * dirU + dirV * dirV + dirW * dirW);
            if (Math.Abs(norm) < Constants.EPSILON) return 0.0;

            return (inflX * dirU + inflY * dirV + inflZ * dirW) / norm;
        }

        /// <summary>
        /// Calculates the total contributions of origin, intermediate, and extremity values from a collection of
        /// tolerance tripletswho correspond a one linkage.
        /// </summary>
        /// <param name="dofs">A sequence of nullable tolerance triplets used to compute the contributions.</param>
        /// <returns>A tuple containing the summed contributions for origin, intermediate, and extremity values.</returns>
        public static (double Ori, double Int, double Extr) Contribution(IEnumerable<ToleranceTriplet?> dofs)
        {
            double ori = 0d, inter = 0d, extr = 0d;

            foreach (var tol in dofs)
            {
                if (tol is null)
                    continue;

                double infl = tol.Infl;

                ori += Math.Abs((tol.Origin?.Value ?? 0d) * infl);
                inter += Math.Abs((tol.Intermediate?.Value ?? 0d) * infl);
                extr += Math.Abs((tol.Extremity?.Value ?? 0d) * infl);
            }

            return (ori, inter, extr);
        }

        /// <summary>
        /// Retourne une COPIE de l'exigence dont les valeurs WC sont calculées
        /// pour la direction demandée. Si (u, v, w) = (0, 0, 0), on utilise la
        /// direction de l'exigence elle-même. Le modèle source n'est pas modifié.
        /// </summary>
        public static ResultsForReq ForDirection(ResultsForReq src,
                                                 double u, double v, double w)
        {
            bool free = Math.Sqrt(u * u + v * v + w * w) > 0;
            double du = free ? u : src.CoordU;
            double dv = free ? v : src.CoordV;
            double dw = free ? w : src.CoordW;

            var copy = src.ShallowCopy();
            copy.Linkages = src.Linkages
                               .Select(l => Compute(l, du, dv, dw))
                               .ToList();
            return copy;
        }
        private static ResultLinkage Compute(ResultLinkage src,
                                           double u, double v, double w)
        {
            var l = src.ShallowCopy();

            // Influence WC d'un triplet 
            double Infl(ToleranceTriplet? t) =>  Math.Abs(ProjectInfluence(t?.InflX ?? 0,
                                                                           t?.InflY ?? 0,
                                                                           t?.InflZ ?? 0,
                                                                           u, v, w));

            var dofs = new[] { l.N, l.T1, l.T2, l.Rn, l.RT1, l.RT2 };
            var infl = dofs.Select(Infl).ToArray();

            // Influence des composantes
            l.N.Infl = infl[0];
            l.T1.Infl = infl[1];
            l.T2.Infl = infl[2];
            l.Rn.Infl = infl[3];
            l.RT1.Infl = infl[4];
            l.RT2.Infl = infl[5];

            //TODO a enlever 
            (l.GlobalContribWCOri, l.GlobalContribWCInt, l.GlobalContribWCExtr) = Contribution(dofs);

            return l;
        }

        /// <summary>
        /// Determines whether any linkage inflation values are significant.
        /// </summary>
        /// <param name="l">The linkage result to evaluate.</param>
        /// <returns>True if any linkage inflation values exceed a negligible threshold; otherwise, false.</returns>
        public static bool LinkageIsUsed(ResultLinkage? l)
        {
            if (l is null)
                return false;

            const double eps = 1e-12;

            return Math.Abs(l.N.Infl) > eps
                || Math.Abs(l.T1.Infl) > eps
                || Math.Abs(l.T2.Infl) > eps
                || Math.Abs(l.Rn.Infl) > eps
                || Math.Abs(l.RT1.Infl) > eps
                || Math.Abs(l.RT2.Infl) > eps;
        }

    }



}
