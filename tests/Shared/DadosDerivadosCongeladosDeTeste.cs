namespace Unifesspa.UniPlus.Testes.Compartilhado;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;

/// <summary>Os dados derivados que a publicação congela do catálogo, para os testes que não os discutem.</summary>
internal static class DadosDerivadosCongeladosDeTeste
{
    private const string Hipotese = "CUMPRIMENTO_OBRIGACAO_LEGAL";

    private const string Finalidade = "Enquadramento do candidato na reserva de vagas da Lei nº 12.711/2012 e nas ações afirmativas do processo seletivo.";

    public static IReadOnlyDictionary<string, DadoDerivadoCongelado> Padrao { get; } = new Dictionary<string, DadoDerivadoCongelado>(StringComparer.Ordinal)
    {
        ["IDADE_NA_DATA_DO_ENVIO"] = new("IDADE_NA_DATA_DO_ENVIO", "Idade na data do envio", "Idade no dia do envio.", null, TipoDoDado.Numerico, QuantidadeDeValores.ValorUnico, "PESSOAL", Hipotese, Finalidade),
        ["FAIXA_ETARIA"] = new("FAIXA_ETARIA", "Faixa etária", "Faixa de idade do candidato.", null, TipoDoDado.Numerico, QuantidadeDeValores.ValorUnico, "PESSOAL", Hipotese, Finalidade),
        ["MODALIDADE"] = new("MODALIDADE", "Modalidade de concorrência", "Modalidades em que o candidato concorre.", null, TipoDoDado.Opcao, QuantidadeDeValores.VariosValores, "INTERNO", Hipotese, Finalidade),
    };
}
