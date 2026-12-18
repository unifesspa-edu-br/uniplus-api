namespace Unifesspa.UniPlus.Configuracao.API.Errors;

using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;

internal static class TurmaDeIngressoErrorMappings
{
    internal static readonly IReadOnlyList<KeyValuePair<string, DomainErrorMapping>> Todos =
    [
        Erro(TurmaDeIngressoErrorCodes.NumeroForaDoIntervalo, 422, "numero_fora_do_intervalo", "Número fora do intervalo"),
        Erro(TurmaDeIngressoErrorCodes.NomeTamanho, 422, "nome_tamanho", "Nome longo demais"),
        Erro(TurmaDeIngressoErrorCodes.AnoDeIngressoInvalido, 422, "ano_de_ingresso_invalido", "Ano de ingresso inválido"),
        Erro(TurmaDeIngressoErrorCodes.PeriodoForaDoCalendario, 422, "periodo_de_ingresso_fora_do_calendario", "Período fora do calendário"),
        Erro(TurmaDeIngressoErrorCodes.TotalDeVagasInvalido, 422, "total_de_vagas_invalido", "Total de vagas inválido"),
        Erro(TurmaDeIngressoErrorCodes.CurriculoInvalido, 422, "curriculo_invalido", "Currículo inválido"),
        Erro(TurmaDeIngressoErrorCodes.VagasDoAnoAcimaDasAutorizadas, 422, "vagas_do_ano_acima_das_autorizadas", "Vagas do ano acima das autorizadas"),
        Erro(TurmaDeIngressoErrorCodes.NumeroJaEmUso, 409, "numero_ja_em_uso_no_ano", "Número de turma já usado no ano"),
        Erro(TurmaDeIngressoErrorCodes.NomeJaEmUso, 409, "nome_ja_em_uso_no_periodo", "Nome de turma já usado no período"),
        Erro(TurmaDeIngressoErrorCodes.NaoEncontrada, 404, "nao_encontrada", "Turma de ingresso não encontrada"),
    ];

    private static KeyValuePair<string, DomainErrorMapping> Erro(string interno, int status, string codigo, string titulo) =>
        new(interno, new DomainErrorMapping(status, $"uniplus.configuracao.turma_de_ingresso.{codigo}", titulo));
}
