namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O que a unidade lê do modo de distribuição das pessoas entre as bancas.</summary>
internal static class ProjecaoDaFormaDeEncaminhamento
{
    internal const string AvisoSemDefinicao =
        "A unidade ainda não definiu o modo de distribuição das pessoas entre as bancas desta análise. Enquanto não definir, vale o modo "
        + "manual: a unidade indica a banca de cada pessoa.";

    internal static AnaliseComBancasDto NaLista(AnaliseComBancas analise, FormaEmVigor emVigor, bool podeAlterar, IReadOnlySet<Guid> prontas) => new(
        podeAlterar,
        analise.PrimeiraBancaId,
        analise.EtapaId,
        analise.Tipo.Nome,
        CodigoComRotulo<TipoDeBanca>.De(analise.Tipo.Codigo),
        analise.Modalidades,
        [.. analise.Bancas.Select((banca, posicao) => new BancaDaAnaliseDto(banca.Id, posicao + 1, prontas.Contains(banca.Id)))],
        new(CodigoComRotulo<FormaDeEncaminhamento>.De(emVigor.Forma), emVigor.Definida, emVigor.ETag, Aviso(emVigor)));

    /// <param name="mudancas">As definições da análise, da mais recente à mais antiga: a primeira é a que vale.</param>
    internal static FormaDeEncaminhamentoLidaDto ComHistorico(IReadOnlyList<DefinicaoDaFormaDeEncaminhamento> mudancas)
    {
        FormaEmVigor emVigor = mudancas.Count == 0 ? FormaEmVigor.SemDefinicao : mudancas[0].ComoFormaEmVigor();
        return new(
            new(CodigoComRotulo<FormaDeEncaminhamento>.De(emVigor.Forma), emVigor.Definida, Aviso(emVigor), [.. mudancas.Select(Mudanca)]),
            emVigor.ETag);
    }

    private static string? Aviso(FormaEmVigor emVigor) => emVigor.Definida ? null : AvisoSemDefinicao;

    private static MudancaDaFormaDeEncaminhamentoDto Mudanca(DefinicaoDaFormaDeEncaminhamento definicao) => new(
        definicao.Numero,
        definicao.FormaAnterior is { } anterior ? CodigoComRotulo<FormaDeEncaminhamento>.De(anterior) : null,
        CodigoComRotulo<FormaDeEncaminhamento>.De(definicao.Forma),
        definicao.DefinidaEm,
        definicao.DefinidaPorNome);
}
