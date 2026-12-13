namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Migrations.RetratoDeAtualizacao;

internal sealed class GeracaoDoRetratoFactAttribute : FactAttribute
{
    public GeracaoDoRetratoFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("UNIPLUS_GERAR_RETRATO_DE_ATUALIZACAO")))
            Skip = "Defina UNIPLUS_GERAR_RETRATO_DE_ATUALIZACAO para gerar o retrato.";
    }
}
