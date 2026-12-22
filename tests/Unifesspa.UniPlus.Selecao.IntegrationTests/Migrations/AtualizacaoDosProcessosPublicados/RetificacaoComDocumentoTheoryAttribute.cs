namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Migrations.AtualizacaoDosProcessosPublicados;

internal sealed class RetificacaoComDocumentoTheoryAttribute : TheoryAttribute
{
    public RetificacaoComDocumentoTheoryAttribute()
    {
        if (Environment.GetEnvironmentVariable(DocumentosDaRetificacao.Variavel) is null)
            Skip = $"Defina {DocumentosDaRetificacao.Variavel} para executar a prova.";
    }
}
