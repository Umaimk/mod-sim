// Analysis.cs - the ORIGINAL analyzer code (Steps 1-5), moved out of Program.cs into a method so the web page can call it.
// It still writes its report with the same Line/Title helpers; the text is captured and returned together with the key numbers.
using static QueueingModel.ConsoleIO;

namespace QueueingModel;

public sealed record AnalysisResult(bool Ok, string Text, Dictionary<string, object?> Key);

public static class Analysis
{
    private static readonly object Gate = new();   // the report is captured through Console.Out, so one run at a time

    public static AnalysisResult Run(string path, double alpha = 0.05)
    {
        lock (Gate)
        {
            var original = Console.Out;
            var writer = new StringWriter();
            Console.SetOut(writer);
            var key = new Dictionary<string, object?>();
            bool ok = true;
            try { Body(path, alpha, key); }
            catch (Exception ex)
            {
                Console.WriteLine($"\nERROR: {ex.Message}");
                ok = false;
            }
            finally { Console.SetOut(original); }
            return new AnalysisResult(ok, writer.ToString(), key);
        }
    }

    private static void Body(string path, double alpha, Dictionary<string, object?> key)
    {
    // ---------- STEP 1: INPUT ----------
    Title("STEP 1: READ DATA");
    var (headers, rows) = DataLoader.ReadCsv(path);
    int arrivalCol = FindColumn(headers, "arrival", "min");
    int startCol = FindColumn(headers, "start", "min");
    int endCol = FindColumn(headers, "end", "min");
    Line($"File: {path}");
    Line($"Arrival column      : {headers[arrivalCol]}");
    Line($"Service start column: {headers[startCol]}");
    Line($"Service end column  : {headers[endCol]}");

    var patients = DataLoader.BuildRecords(rows, arrivalCol, startCol, endCol);
    var interArrivals = new List<double>();
    for (int i = 1; i < patients.Count; i++)
        interArrivals.Add(patients[i].Arrival - patients[i - 1].Arrival);
    var serviceTimes = patients.Select(p => p.ServiceTime).ToList();
    Line($"Patients: {patients.Count}  |  Inter-arrival times: {interArrivals.Count}  |  Service times: {serviceTimes.Count}");
    Line("Inter-arrival = arrival(i) - arrival(i-1);  Service time = service end - service start");

    // ---------- STEP 2: BASIC CALCULATIONS ----------
    var arr = new SampleStats(interArrivals);
    var svc = new SampleStats(serviceTimes);
    double lambda = 1.0 / arr.Mean;
    double mu = 1.0 / svc.Mean;
    double rho = lambda / mu;

    Title("STEP 2: MEANS, VARIANCES, LAMBDA, MU, RHO");
    Line($"Mean inter-arrival = {F(arr.Mean)} min      Variance = {F(arr.Variance)}");
    Line($"Mean service time  = {F(svc.Mean)} min      Variance = {F(svc.Variance)}      min = {F(svc.Min)}, max = {F(svc.Max)}");
    Line($"lambda = 1 / {F(arr.Mean)} = {F(lambda)} per min");
    Line($"mu     = 1 / {F(svc.Mean)} = {F(mu)} per min");
    Line($"rho    = lambda / mu = {F(lambda)} / {F(mu)} = {F(rho)}");
    Line($"Observed average waiting time in the data = {F(patients.Average(p => p.Wait))} min");
    double firstStart = patients[0].ServiceStart;
    int waitingAtOpening = patients.Count(p => p.Arrival < firstStart);
    Line($"Patients already waiting when service started (arrived before the first service start): {waitingAtOpening}");
    key["patients"] = patients.Count;
    key["meanInterArrival"] = arr.Mean; key["varInterArrival"] = arr.Variance;
    key["meanService"] = svc.Mean; key["varService"] = svc.Variance;
    key["lambda"] = lambda; key["mu"] = mu; key["rho"] = rho;
    key["observedWait"] = patients.Average(p => p.Wait);
    key["waitingAtOpening"] = waitingAtOpening;
    key["serverStart"] = firstStart - patients[0].Arrival;

    // ---------- STEP 3: DISTRIBUTION TESTS ----------
    var arrAnalysis = DistributionAnalysis.Analyze("Inter-arrival times", interArrivals, alpha);
    var svcAnalysis = DistributionAnalysis.Analyze("Service times", serviceTimes, alpha);
    Title("STEP 3: CHI-SQUARE TESTS ON SEVERAL DISTRIBUTIONS");
    Line("chi-square = sum of (Observed - Expected)^2 / Expected, expected = n * (F(upper) - F(lower)).");
    Line("A distribution FITS when chi-square <= critical value (equivalently p-value > alpha).");
    PrintAnalysis(arrAnalysis);
    PrintAnalysis(svcAnalysis);

    // ---------- STEP 4: DECISION ----------
    var decision = ModelSelector.Decide(arrAnalysis, svcAnalysis);
    string modelName = decision.Model == ModelType.MM1 ? "M/M/1" : decision.Model == ModelType.MG1 ? "M/G/1" : "G/G/1";
    key["model"] = modelName; key["arrivalDist"] = arrAnalysis.Verdict; key["serviceDist"] = svcAnalysis.Verdict; key["rule"] = decision.Rule;
    Title("STEP 4: DISTRIBUTIONS USED AND WHY THIS MODEL");
    Line($"Arrival process : {arrAnalysis.Verdict}  -> letter {arrAnalysis.Letter}");
    Line($"Service process : {svcAnalysis.Verdict}  -> letter {svcAnalysis.Letter}");
    Line("Rules: both Exponential = M/M/1;  only arrivals Exponential = M/G/1;  otherwise = G/G/1.");
    Line($"Selected model = {modelName} because {decision.Rule}.");
    if (decision.Model == ModelType.MM1)
    {
        Line("Exponential arrivals mean Poisson arrivals, and Exponential service is memoryless, so the M/M/1 formulas apply directly.");
        if (arrAnalysis.Accepted?.Distribution.Name == DistributionFactory.Geometric ||
            svcAnalysis.Accepted?.Distribution.Name == DistributionFactory.Geometric)
            Line("Geometric is the whole-minute version of the Exponential distribution (times are recorded in whole minutes), so it counts as M.");
    }
    else if (decision.Model == ModelType.MG1)
    {
        Line("Exponential inter-arrival times mean Poisson arrivals (M), while the service times are not Exponential, so service is General (G).");
        Line(svcAnalysis.Accepted?.Distribution.Name == "Uniform"
            ? "Service is Uniform, and sigma^2 = (max - min)^2 / 12 is exactly the variance of a Uniform distribution, so the M/G/1 formula matches the data."
            : "NOTE: the given sigma^2 = (max - min)^2 / 12 assumes Uniform service times, and the data do not fit Uniform; treat the M/G/1 numbers as approximate.");
    }
    else
        Line("G/G/1 uses the sample variances of inter-arrival and service times (Ca^2, Cs^2), so it does not need any particular distribution shape.");

    // ---------- STEP 5: STABILITY + FORMULAS ----------
    Title($"STEP 5: {modelName} CALCULATIONS");
    Line($"Stability check: rho = {F(rho)}  " + (rho < 1 ? "< 1 -> stable, formulas can be used." : ">= 1 -> UNSTABLE."));
    if (rho >= 1)
    {
        Line("Arrivals are faster than service, the queue grows forever, so Lq, Wq, W, L cannot be calculated.");
        Line($"Proof from data: first patient waited {F(patients[0].Wait, 1)} min, last patient waited {F(patients[^1].Wait, 1)} min.");
        return;
    }

    QueueMetrics m;
    if (decision.Model == ModelType.MM1)
    {
        m = QueueModels.MM1(lambda, mu);
        Line($"Idle time = 1 - rho = 1 - {F(rho)} = {F(m.IdleProbability)}");
        Line($"Lq = rho^2 / (1 - rho) = {F(rho * rho)} / {F(1 - rho)} = {F(m.Lq)}");
    }
    else if (decision.Model == ModelType.MG1)
    {
        double sigma2 = Math.Pow(svc.Max - svc.Min, 2) / 12.0;
        m = QueueModels.MG1(lambda, mu, sigma2);
        Line($"Sigma^2 = (max - min)^2 / 12 = ({F(svc.Max)} - {F(svc.Min)})^2 / 12 = {F(sigma2)}");
        Line($"Idle time = 1 - rho = {F(m.IdleProbability)}");
        Line($"Lq = lambda^2 * sigma^2 / (2(1 - rho)) = ({F(lambda)}^2 * {F(sigma2)}) / (2 * {F(1 - rho)}) = {F(m.Lq)}");
    }
    else
    {
        m = QueueModels.GG1(lambda, mu, arr.Variance, svc.Variance);
        double ca2 = m.Extras[0].Value, cs2 = m.Extras[1].Value;
        Line($"Ca^2 = var(arrival) / (1/lambda)^2 = {F(arr.Variance)} / {F(Math.Pow(1 / lambda, 2))} = {F(ca2)}");
        Line($"Cs^2 = var(service) / (1/mu)^2     = {F(svc.Variance)} / {F(Math.Pow(1 / mu, 2))} = {F(cs2)}");
        Line($"Idle time = 1 - rho = {F(m.IdleProbability)}");
        Line($"Lq = rho^2 (1+Cs^2)(Ca^2 + rho^2 Cs^2) / (2(1-rho)(1+rho^2 Cs^2)) = {F(m.Lq)}");
    }
    Line($"Wq = Lq / lambda = {F(m.Lq)} / {F(lambda)} = {F(m.Wq)} min");
    Line($"W  = Wq + 1/mu = {F(m.Wq)} + {F(1 / mu)} = {F(m.W)} min");
    Line($"L  = lambda * W = {F(lambda)} * {F(m.W)} = {F(m.L)}");

    key["idle"] = m.IdleProbability; key["lq"] = m.Lq; key["wq"] = m.Wq; key["w"] = m.W; key["l"] = m.L;
    PrintMetrics(m);
    Line("");
    Line($"Observed average wait in the data = {F(patients.Average(p => p.Wait))} min versus formula Wq = {F(m.Wq)} min.");
    if (waitingAtOpening > 0)
        Line($"The formulas describe the steady state. The {waitingAtOpening} patients waiting before opening add extra waiting that the formulas do not include.");
    return;
    }

    // Finds the column whose header contains both words (e.g. "arrival" and "min").
    static int FindColumn(string[] headers, string word1, string word2)
    {
        for (int i = 0; i < headers.Length; i++)
        {
            string h = headers[i].ToLowerInvariant();
            if (h.Contains(word1) && h.Contains(word2)) return i;
        }
        throw new InvalidDataException($"No column header contains '{word1}' and '{word2}'.");
    }
}
