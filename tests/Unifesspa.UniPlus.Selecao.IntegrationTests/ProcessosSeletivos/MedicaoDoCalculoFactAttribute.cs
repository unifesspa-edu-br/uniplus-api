namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

/// <summary>Teste de grande volume, lento demais para toda execução da suíte: só roda quando a variável de ambiente está definida.</summary>
internal sealed class MedicaoDoCalculoFactAttribute : FactAttribute
{
    public MedicaoDoCalculoFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("UNIPLUS_MEDIR_CALCULO_DA_CLASSIFICACAO")))
            Skip = "Defina UNIPLUS_MEDIR_CALCULO_DA_CLASSIFICACAO para gravar o cálculo de 20 mil inscrições e medir.";
    }
}
