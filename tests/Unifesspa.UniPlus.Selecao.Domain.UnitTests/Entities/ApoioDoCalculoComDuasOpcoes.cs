namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ListaDeEspera;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ClassificacaoDasInscricoes.ProcessosDeTeste;

/// <summary>Cálculos registrados de dois cursos, em que cada pessoa pode ter duas opções.</summary>
internal static class ApoioDoCalculoComDuasOpcoes
{
    internal static CalculoDaClassificacao CalculoComDuasOpcoes(RegraEliminacao[] eliminacoes, params PessoaNoCalculo[] pessoas) =>
        RegistrarSemListaDeEspera(Calcular(eliminacoes, pessoas));

    private static IReadOnlyList<ClassificacaoDaOferta> Calcular(RegraEliminacao[] eliminacoes, PessoaNoCalculo[] pessoas)
    {
        VagasDeclaradas vagas = Cursos(2, [new("AC", 1)], ApoioDoCalculoDaClassificacao.CursoA, ApoioDoCalculoDaClassificacao.CursoB);
        RegrasDaClassificacaoDoProcesso regras = RegrasDaClassificacaoDoProcesso.Da(Avaliacao(eliminacoes).Para(vagas), vagas);
        return ClassificacaoDoProcesso.Calcular(regras, pessoas).Should().BeAssignableTo<ClassificacaoCalculada>().Which.Ofertas;
    }

    // A lista de espera vazia deixa registrar as participações das duas opções como cálculo concluído.
    private static CalculoDaClassificacao RegistrarSemListaDeEspera(IReadOnlyList<ClassificacaoDaOferta> ofertas) =>
        ApoioDoCalculoDaClassificacao.Registrar(new ClassificacaoConcluida(
            ofertas, [.. ofertas.Select(static oferta => new ListaDeEsperaMontada(oferta.OfertaCursoOrigemId, []))]));
}
