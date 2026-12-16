namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;

using System.Text;
using System.Text.Json.Nodes;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services.ExportacaoDaVersaoPublicada;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Selecao.Infrastructure.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// O documento da configuração que sai de um processo montado pelos métodos do agregado, pelo mesmo caminho da exportação da versão
/// publicada: o congelamento canônico e a projeção para o formato da versão 1. Não descreve o conteúdo uma segunda vez, para que o
/// documento e a tela partam do mesmo processo.
/// </summary>
internal static class DocumentoDoProcessoDeTeste
{
    private static readonly ProjecaoDaVersaoPublicada Projecao = new(new EsquemaDoDocumentoDaConfiguracao(), Microsoft.Extensions.Logging.Abstractions.NullLogger<ProjecaoDaVersaoPublicada>.Instance);

    /// <summary>O documento do processo com os motivos de decisão que ele escolheu, que a raiz não guarda.</summary>
    internal static JsonObject Exportar(ProcessoSeletivo processo, IReadOnlyList<MotivoEscolhidoComOrigem> motivosEscolhidos, bool declararPublico = true)
    {
        ArgumentNullException.ThrowIfNull(processo);
        ArgumentNullException.ThrowIfNull(motivosEscolhidos);

        EntradaCanonicalizacao entrada = new(
            processo, ProcessoConformeFactory.Dados(), ApoioDaPublicacaoDoProcessoSeletivo.HashFixo, "America/Belem",
            Retificacao: null, Conformidade: null, DadosDoCatalogo(processo))
        {
            Configuracao = processo.Declaracao([.. motivosEscolhidos.Select(static motivo => MotivoDeDecisaoDeclarado.DaEscolha(motivo.Escolhido))]),
        };
        return Projetar(entrada, declararPublico);
    }

    private static JsonObject Projetar(EntradaCanonicalizacao entrada, bool declararPublico)
    {
        SnapshotCanonico congelado = new SnapshotPublicacaoCanonicalizer().Canonicalizar(entrada);
        JsonObject documento = Projecao.Projetar(new(Guid.Empty, 1, DateTimeOffset.UnixEpoch, Encoding.UTF8.GetString(congelado.Bytes))).Value!;
        if (declararPublico)
        {
            DeclararPublicoDasEtapas(documento);
        }

        return documento;
    }

    private static void DeclararPublicoDasEtapas(JsonObject documento)
    {
        foreach (JsonNode? etapa in documento["etapas"]?.AsArray() ?? [])
        {
            etapa!["condicaoDoPublico"] = JsonNode.Parse("""[[{"codigoDoDado":"MODALIDADE","operador":"IGUAL","valor":"AC"}]]""");
        }
    }

    private static DadosDeCatalogoDaConfiguracaoPublicada DadosDoCatalogo(ProcessoSeletivo processo) => new(
        ValoresSelecionaveisCongelados: CatalogoDoConjuntoBasico.ComValoresCongelados(),
        TiposDeAtoCongelados: TiposDeAtoCongeladosDeTeste.Dos(processo),
        DadosDerivadosCongelados: DadosDerivadosCongeladosDeTeste.Padrao);
}
