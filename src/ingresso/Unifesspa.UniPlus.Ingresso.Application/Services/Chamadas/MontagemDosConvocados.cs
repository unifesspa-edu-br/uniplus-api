namespace Unifesspa.UniPlus.Ingresso.Application.Services.Chamadas;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Ingresso.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Ingresso.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Contracts;

/// <summary>
/// Junta o que a proposta decidiu sobre cada pessoa aos dados lidos dela. O dado permitido que falta é erro de programa, e
/// nunca um campo em branco; a mensagem não identifica a pessoa.
/// </summary>
internal static class MontagemDosConvocados
{
    public static IReadOnlyList<ConvocadoDaPropostaDto> Montar(
        IReadOnlyList<ConvocadoNaProposta> convocados, OfertaNaVersaoVigente oferta, DadosLidosDosConvocados dados)
    {
        Dictionary<string, ModalidadeDaPropostaDto> modalidades = oferta.Modalidades.ToDictionary(
            static modalidade => modalidade.Codigo,
            static modalidade => new ModalidadeDaPropostaDto(modalidade.Codigo, modalidade.Nome),
            StringComparer.Ordinal);

        return [.. convocados.Select(convocado => ComModalidades(Convocado(convocado, dados), convocado, modalidades, dados))];
    }

    private static ConvocadoDaPropostaDto Convocado(ConvocadoNaProposta convocado, DadosLidosDosConvocados dados) => new()
    {
        NumeroInscricao = Exigir(dados.Numeros, convocado.InscricaoId, "o número da inscrição"),
        Nome = dados.Nomes is null ? null : Exigir(dados.Nomes, convocado.InscricaoId, "o nome"),
        CpfMascarado = dados.CpfsMascarados is null ? null : Exigir(dados.CpfsMascarados, convocado.InscricaoId, "o CPF"),
        NotaFinal = convocado.Desempenho.NotaFinal,
        OrdemDeClassificacao = convocado.Desempenho.OrdemDeClassificacao,
        OrdemDePreenchimento = convocado.Posicao,
        Tipo = CodigoComRotulo<TipoDaConvocacao>.De(convocado.Tipo),
        SolicitouFada = dados.SolicitacoesDoFada is null
            ? null
            : Exigir(dados.SolicitacoesDoFada, convocado.InscricaoId, "a resposta sobre o FADA"),
    };

    // As três modalidades têm a mesma classe: ou saem todas, ou nenhuma.
    private static ConvocadoDaPropostaDto ComModalidades(
        ConvocadoDaPropostaDto item, ConvocadoNaProposta convocado, Dictionary<string, ModalidadeDaPropostaDto> modalidades,
        DadosLidosDosConvocados dados) =>
        dados.ModalidadesConcorridas is null
            ? item
            : item with
            {
                ModalidadeDaConvocacao = Modalidade(modalidades, convocado.Grupo.Modalidade.Codigo),
                ModalidadeDaVaga = Modalidade(modalidades, convocado.ModalidadeDaVaga),
                ModalidadesConcorridas =
                [
                    .. Exigir(dados.ModalidadesConcorridas, convocado.InscricaoId, "as modalidades em que concorria")
                        .Select(codigo => Modalidade(modalidades, codigo)),
                ],
            };

    private static ModalidadeDaPropostaDto Modalidade(Dictionary<string, ModalidadeDaPropostaDto> modalidades, string codigo) =>
        modalidades.GetValueOrDefault(codigo)
        ?? throw new InvalidOperationException("Há convocado com modalidade que o curso não oferta na versão do edital.");

    private static T Exigir<T>(IReadOnlyDictionary<Guid, T> lidos, Guid inscricaoId, string dado)
        where T : notnull =>
        lidos.TryGetValue(inscricaoId, out T? valor)
            ? valor
            : throw new InvalidOperationException($"Há convocado na proposta sem {dado}.");
}
