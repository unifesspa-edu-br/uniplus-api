namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;

using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

/// <summary>O documento da configuração que a retificação de teste envia quando o cenário não muda nada nele.</summary>
internal static class ConfiguracaoDeTeste
{
    /// <summary>
    /// O documento sem parte nenhuma: a leitura e a projeção da versão base dos testes também são vazias, então nenhuma
    /// diferença nem período chega à retificação.
    /// </summary>
    internal const string SemMudancas = "{}";

    /// <summary>O que o documento enviado muda em relação à base: nada.</summary>
    internal static DocumentoDaRetificacao SemAlteracoes { get; } = new(AlteracoesDoDocumento.Nenhuma, new PeriodosRetificados([], []), DeclaracoesDoDocumentoLidas.De(new System.Text.Json.Nodes.JsonObject()), new System.Text.Json.Nodes.JsonObject());
}
