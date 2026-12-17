namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.TestSupport;

using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;

/// <summary>Oferta de curso e corpos de turma de ingresso prontos para os testes dos handlers das turmas.</summary>
internal static class OfertaComTurmasDeTeste
{
    internal const string Curriculo = "2876732";

    internal static OfertaCurso Oferta(int? vagasAnuais = 30)
    {
        UnidadeOfertante unidade = UnidadeOfertante.Criar(
            Guid.CreateVersion7(), "FACET", "Faculdade de Computação e Engenharia Elétrica", "Faculdade").Value!;

        return OfertaCurso.Criar(
            Guid.CreateVersion7(), Guid.CreateVersion7(), unidade,
            new DeclaracaoDaOfertaDeCurso(
                "MED_BACHARELADO_MARABA", "REGULAR", "PRESENCIAL", "EXTENSIVO", "REGULAR", ["MATUTINO"], "123456", "MED-01",
                VagasAnuaisAutorizadas: vagasAnuais)).Value!;
    }

    internal static DadosDaTurmaDeIngresso Dados(
        int? numero = 1, string? nome = "Entrada do 1º semestre", int? ano = 2027, int? periodo = 2, int? vagas = 15, string? curriculo = Curriculo) =>
        new(numero, nome, ano, periodo, vagas, curriculo);

    internal static TurmaDeIngresso Cadastrada(OfertaCurso oferta, DadosDaTurmaDeIngresso dados) =>
        oferta.CadastrarTurmaDeIngresso(dados.Declaracao()).Value!;
}
