namespace Unifesspa.UniPlus.Configuracao.API.Errors;

using Microsoft.AspNetCore.Http;

using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;

/// <summary>Mapeamentos HTTP dos erros da turma de ingresso da oferta de curso (ADR-0066, Emenda 2).</summary>
internal static class TurmaDeIngressoErrorMappings
{
    internal static readonly IReadOnlyList<KeyValuePair<string, DomainErrorMapping>> Todos =
    [
        new(TurmaDeIngressoErrorCodes.NumeroForaDoIntervalo,
            new DomainErrorMapping(
                StatusCodes.Status422UnprocessableEntity,
                "uniplus.configuracao.turma_de_ingresso.numero_fora_do_intervalo",
                "Número da turma de ingresso fora do intervalo de 1 a 99")),

        new(TurmaDeIngressoErrorCodes.NomeTamanho,
            new DomainErrorMapping(
                StatusCodes.Status422UnprocessableEntity,
                "uniplus.configuracao.turma_de_ingresso.nome_tamanho",
                "Tamanho do nome da turma de ingresso inválido")),

        new(TurmaDeIngressoErrorCodes.AnoDeIngressoInvalido,
            new DomainErrorMapping(
                StatusCodes.Status422UnprocessableEntity,
                "uniplus.configuracao.turma_de_ingresso.ano_de_ingresso_invalido",
                "Ano de ingresso da turma fora do intervalo de 2000 a 2100")),

        new(TurmaDeIngressoErrorCodes.PeriodoDeIngressoForaDoCalendario,
            new DomainErrorMapping(
                StatusCodes.Status422UnprocessableEntity,
                "uniplus.configuracao.turma_de_ingresso.periodo_de_ingresso_fora_do_calendario",
                "Período de ingresso fora do calendário de 4 períodos do sistema acadêmico")),

        new(TurmaDeIngressoErrorCodes.TotalDeVagasInvalido,
            new DomainErrorMapping(
                StatusCodes.Status422UnprocessableEntity,
                "uniplus.configuracao.turma_de_ingresso.total_de_vagas_invalido",
                "Total de vagas da turma de ingresso inválido")),

        new(TurmaDeIngressoErrorCodes.CurriculoInvalido,
            new DomainErrorMapping(
                StatusCodes.Status422UnprocessableEntity,
                "uniplus.configuracao.turma_de_ingresso.curriculo_invalido",
                "Identificador do currículo da turma de ingresso inválido")),

        new(TurmaDeIngressoErrorCodes.VagasDoAnoAcimaDasAutorizadas,
            new DomainErrorMapping(
                StatusCodes.Status422UnprocessableEntity,
                "uniplus.configuracao.turma_de_ingresso.vagas_do_ano_acima_das_autorizadas",
                "Soma das vagas das turmas do ano acima das vagas anuais autorizadas da oferta")),

        new(TurmaDeIngressoErrorCodes.NumeroJaEmUsoNoAno,
            new DomainErrorMapping(
                StatusCodes.Status409Conflict,
                "uniplus.configuracao.turma_de_ingresso.numero_ja_em_uso_no_ano",
                "Já existe uma turma de ingresso com este número na oferta, no mesmo ano")),

        new(TurmaDeIngressoErrorCodes.NomeJaEmUsoNoPeriodo,
            new DomainErrorMapping(
                StatusCodes.Status409Conflict,
                "uniplus.configuracao.turma_de_ingresso.nome_ja_em_uso_no_periodo",
                "Já existe uma turma de ingresso com este nome na oferta, no mesmo ano e período")),

        new(TurmaDeIngressoErrorCodes.NaoEncontrada,
            new DomainErrorMapping(
                StatusCodes.Status404NotFound,
                "uniplus.configuracao.turma_de_ingresso.nao_encontrada",
                "Turma de ingresso não encontrada")),
    ];
}
