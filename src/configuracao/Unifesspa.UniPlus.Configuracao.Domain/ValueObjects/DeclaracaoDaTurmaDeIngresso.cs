namespace Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;

/// <summary>
/// O que a gestão declara de uma turma de ingresso, em cadastro e em alteração, ainda como chega: qualquer campo pode estar
/// ausente, e o texto ainda não foi aparado. A oferta a que a turma pertence vem do endereço do pedido, nunca do corpo.
/// </summary>
/// <param name="Numero">Número da turma, de 1 a 99, único na oferta e no ano de ingresso.</param>
/// <param name="Nome">Nome da turma, único na oferta, no ano e no período de ingresso.</param>
/// <param name="AnoDeIngresso">Ano em que as pessoas entram, de 2000 a 2100.</param>
/// <param name="PeriodoDeIngresso">Período do calendário de 4 períodos do sistema acadêmico, de 1 a 4.</param>
/// <param name="TotalDeVagas">Quantas vagas a turma tem, no mínimo 1.</param>
/// <param name="IdentificadorDoCurriculoNoSistemaAcademico">Currículo no sistema acadêmico, sempre informado, nunca deduzido.</param>
public sealed record DeclaracaoDaTurmaDeIngresso(
    int? Numero,
    string? Nome,
    int? AnoDeIngresso,
    int? PeriodoDeIngresso,
    int? TotalDeVagas,
    string? IdentificadorDoCurriculoNoSistemaAcademico);
