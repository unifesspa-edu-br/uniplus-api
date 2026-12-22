namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ListaDeEspera;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ClassificacaoDasInscricoes.ProcessosDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OrdemDosCandidatos.CandidatosDeTeste;

/// <summary>Cálculos registrados de dois cursos, em que cada pessoa pode ter duas opções, e a situação de cada pessoa neles.</summary>
internal static class ApoioDoParecerDaClassificacao
{
    internal static CalculoDaClassificacao CalculoComDuasOpcoes(RegraEliminacao[] eliminacoes, params PessoaNoCalculo[] pessoas) =>
        RegistrarSemListaDeEspera(Calcular(eliminacoes, pessoas));

    /// <summary>Como se a leitura do banco não tivesse trazido as edições das participações.</summary>
    internal static CalculoDaClassificacao CalculoSemAsEdicoes(RegraEliminacao[] eliminacoes, params PessoaNoCalculo[] pessoas) =>
        RegistrarSemListaDeEspera([.. Calcular(eliminacoes, pessoas).Select(static oferta => oferta with
        {
            Participacoes = [.. oferta.Participacoes.Select(static participacao => participacao with { Edicoes = new([], null) })],
        })]);

    private static IReadOnlyList<ClassificacaoDaOferta> Calcular(RegraEliminacao[] eliminacoes, PessoaNoCalculo[] pessoas)
    {
        VagasDeclaradas vagas = Cursos(2, [new("AC", 1)], ApoioDoCalculoDaClassificacao.CursoA, ApoioDoCalculoDaClassificacao.CursoB);
        RegrasDaClassificacaoDoProcesso regras = RegrasDaClassificacaoDoProcesso.Da(Avaliacao(eliminacoes).Para(vagas), vagas);
        return ClassificacaoDoProcesso.Calcular(regras, pessoas).Should().BeAssignableTo<ClassificacaoCalculada>().Which.Ofertas;
    }

    // A lista de espera não interessa ao parecer; vazia, ela deixa registrar as participações das duas opções como cálculo concluído.
    private static CalculoDaClassificacao RegistrarSemListaDeEspera(IReadOnlyList<ClassificacaoDaOferta> ofertas) =>
        ApoioDoCalculoDaClassificacao.Registrar(new ClassificacaoConcluida(
            ofertas, [.. ofertas.Select(static oferta => new ListaDeEsperaMontada(oferta.OfertaCursoOrigemId, []))]));

    internal static ParticipacaoNoCalculo[] Participacoes(this CalculoDaClassificacao calculo, int pessoa) =>
        [.. calculo.Ofertas.SelectMany(static oferta => oferta.Participacoes).Where(participacao => participacao.InscricaoId == Identidade(pessoa))];

    internal static SituacaoDaPessoaNoCalculo Situacao(this CalculoDaClassificacao calculo, int pessoa) =>
        SituacaoDaPessoaNoCalculo.DasPessoas(calculo, [Identidade(pessoa)]).Single();
}
