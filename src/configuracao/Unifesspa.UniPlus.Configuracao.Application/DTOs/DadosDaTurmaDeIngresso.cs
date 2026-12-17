namespace Unifesspa.UniPlus.Configuracao.Application.DTOs;

using System.ComponentModel;

using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>
/// O corpo do cadastro e da alteração de uma turma de ingresso: os seis campos, sem identificadores (a oferta e a turma vão
/// só no endereço). A alteração substitui a turma inteira, então quem altera reenvia todos os campos.
/// </summary>
/// <remarks>
/// Os campos são anuláveis (ADR-0125): sem valor padrão, para o contrato os listar como obrigatórios, e nulos, para o campo
/// ausente chegar à validação de domínio e voltar como recusa do campo, junto com as outras.
/// </remarks>
public sealed record DadosDaTurmaDeIngresso(
    [property: ObrigatorioNoContrato, Description("Número da turma, de 1 a 99, único na oferta e no ano de ingresso. " + TextosDoContrato.CampoObrigatorio)]
    int? Numero,
    [property: ObrigatorioNoContrato, Description("Nome da turma, até 200 caracteres, único na oferta, no ano e no período de ingresso, sem diferenciar maiúsculas e acentos. " + TextosDoContrato.CampoObrigatorio)]
    string? Nome,
    [property: ObrigatorioNoContrato, Description("Ano de ingresso, de 2000 a 2100. " + TextosDoContrato.CampoObrigatorio)]
    int? AnoDeIngresso,
    [property: ObrigatorioNoContrato, Description("Período de ingresso no calendário de 4 períodos do sistema acadêmico, de 1 a 4; os períodos 2 e 4 são os semestres regulares. " + TextosDoContrato.CampoObrigatorio)]
    int? PeriodoDeIngresso,
    [property: ObrigatorioNoContrato, Description("Total de vagas da turma, no mínimo 1. A soma das vagas das turmas do mesmo ano não passa das vagas anuais autorizadas da oferta. " + TextosDoContrato.CampoObrigatorio)]
    int? TotalDeVagas,
    [property: ObrigatorioNoContrato, Description("Identificador do currículo no sistema acadêmico, até 50 caracteres, guardado sem interpretação; nunca é deduzido. " + TextosDoContrato.CampoObrigatorio)]
    string? IdentificadorDoCurriculoNoSistemaAcademico)
{
    /// <summary>O que a gestão declara da turma, ainda como chegou.</summary>
    public DeclaracaoDaTurmaDeIngresso Declaracao() => new(
        Numero, Nome, AnoDeIngresso, PeriodoDeIngresso, TotalDeVagas, IdentificadorDoCurriculoNoSistemaAcademico);
}
