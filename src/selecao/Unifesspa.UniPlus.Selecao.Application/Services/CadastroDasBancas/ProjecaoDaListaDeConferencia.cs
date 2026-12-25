namespace Unifesspa.UniPlus.Selecao.Application.Services.CadastroDasBancas;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O que a unidade lê da lista de conferência de uma análise.</summary>
internal static class ProjecaoDaListaDeConferencia
{
    internal const string AvisoSemLista = "Análise sem lista de conferência";
    internal const string AvisoDeListasDiferentes = "As bancas desta análise não têm a mesma lista de conferência no edital. "
        + "Para cada banca, vale o que o edital declara para ela. Se quiser uma só lista, escolha a da análise.";

    /// <summary>
    /// Junta à análise a lista que vale para ela: a que a unidade escolheu ou, sem escolha, a que o edital declara para todas as
    /// bancas dela.
    /// </summary>
    internal static AnaliseComBancasDto Acrescentar(AnaliseComBancasDto naLista, AnaliseComBancas analise, CadastrosDasAnalises cadastros)
    {
        EscolhaDaListaDeConferencia? escolha = cadastros.ListasDeConferencia.GetValueOrDefault(analise.PrimeiraBancaId);
        ListaDeConferenciaDaAnaliseDto? lista = escolha is null ? DoEdital(analise) : Escolhida(escolha);
        return naLista with
        {
            ListaDeConferencia = lista,
            EtagDaListaDeConferencia = (escolha?.ComoRevisao() ?? RevisaoDoRegistro.SemRegistro).ETag,
            AvisoDaListaDeConferencia = lista is null ? AvisoSemListaUnica(analise) : null,
        };
    }

    private static string? AvisoSemListaUnica(AnaliseComBancas analise)
    {
        if (!TemAMesmaListaNoEdital(analise))
        {
            return AvisoDeListasDiferentes;
        }

        return analise.Tipo.JulgaRecurso ? null : AvisoSemLista;
    }

    private static ListaDeConferenciaDaAnaliseDto Escolhida(EscolhaDaListaDeConferencia escolha) => new(
        CodigoComRotulo<OrigemDaListaDeConferencia>.De(OrigemDaListaDeConferencia.EscolhidaPelaUnidade),
        [.. escolha.Itens.Select(static item => new ItemDaListaDaAnaliseDto(item.Chave.Valor, item.Texto))])
    {
        ListaId = escolha.ListaId,
        Codigo = escolha.ListaCodigo,
        Nome = escolha.ListaNome,
        EscolhidaEm = escolha.EscolhidaEm,
        EscolhidaPorNome = escolha.EscolhidaPorNome,
    };

    // Cada banca confere pela lista que o edital declara para ela: só há lista da análise quando todas declaram a mesma.
    private static ListaDeConferenciaDaAnaliseDto? DoEdital(AnaliseComBancas analise) =>
        TemAMesmaListaNoEdital(analise) && ItensDoEdital(analise.Bancas[0]) is { Length: > 0 } itens
            ? new(CodigoComRotulo<OrigemDaListaDeConferencia>.De(OrigemDaListaDeConferencia.DeclaradaNoEdital), itens)
            : null;

    private static bool TemAMesmaListaNoEdital(AnaliseComBancas analise) =>
        analise.Bancas.Skip(1).All(banca => ItensDoEdital(banca).SequenceEqual(ItensDoEdital(analise.Bancas[0])));

    private static ItemDaListaDaAnaliseDto[] ItensDoEdital(BancaDaAnalise banca) =>
        [.. banca.ItensDoEdital.OrderBy(static item => item.Posicao).Select(static item => new ItemDaListaDaAnaliseDto(item.Chave.Valor, item.Texto))];
}
