namespace Unifesspa.UniPlus.Selecao.Infrastructure.AcessoAoGoogle;

using System.Diagnostics;

/// <summary>Correlaciona as trocas com a operação da API, usando apenas metadados operacionais.</summary>
internal static class RastreamentoDoAcessoAoGoogle
{
    public const string NomeDaFonte = "Unifesspa.UniPlus.GoogleWorkspace";

    private static readonly ActivitySource Fonte = new(NomeDaFonte);

    internal static Activity? Iniciar(PassoDoAcessoAoGoogle passo)
    {
        Activity? atividade = Fonte.StartActivity("google.workspace.autenticar");
        atividade?.SetTag("uniplus.google.etapa", passo.ToString());

        return atividade;
    }
}
