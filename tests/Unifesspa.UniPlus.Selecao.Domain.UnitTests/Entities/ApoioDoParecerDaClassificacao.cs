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
    internal static CalculoDaClassificacao CalculoComDuasOpcoes(RegraEliminacao[] eliminacoes, params PessoaNoCalculo[] pessoas)
    {
        RegrasDaClassificacaoDoProcesso regras = RegrasDaClassificacaoDoProcesso.Da(
            Avaliacao(eliminacoes), Cursos(2, [new("AC", 1)], ApoioDoCalculoDaClassificacao.CursoA, ApoioDoCalculoDaClassificacao.CursoB));
        ClassificacaoCalculada calculada = ClassificacaoDoProcesso.Calcular(regras, pessoas).Should().BeAssignableTo<ClassificacaoCalculada>().Which;

        // A lista de espera não interessa ao parecer; vazia, ela deixa registrar as participações das duas opções como cálculo concluído.
        return ApoioDoCalculoDaClassificacao.Registrar(new ClassificacaoConcluida(
            calculada.Ofertas, [.. calculada.Ofertas.Select(static oferta => new ListaDeEsperaMontada(oferta.OfertaCursoOrigemId, []))]));
    }

    internal static ParticipacaoNoCalculo[] Participacoes(this CalculoDaClassificacao calculo, int pessoa) =>
        [.. calculo.Ofertas.SelectMany(static oferta => oferta.Participacoes).Where(participacao => participacao.InscricaoId == Identidade(pessoa))];

    internal static SituacaoDaPessoaNoCalculo Situacao(this CalculoDaClassificacao calculo, int pessoa) =>
        SituacaoDaPessoaNoCalculo.De(calculo.Participacoes(pessoa));
}
