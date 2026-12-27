namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ClassificacaoDasInscricoes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.NotaDaOferta;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OcupacaoDasVagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static PessoasDeTeste;
using static ProcessosDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OrdemDosCandidatos.CandidatosDeTeste;

public sealed class ReversaoDaEliminacaoPorRecursoTests
{
    private static readonly Guid Curso = Identidade(1);
    private static readonly IReadOnlyList<PesoDaArea> Pesos = [.. AreaDoEnem.Todas.Select(static area => new PesoDaArea(area, 1m))];

    [Fact]
    public void Calcular_NotaCorrigidaAcimaDoMinimo_ReclassificaEReordenaAsPessoas()
    {
        EdicaoDoEnemNaOferta original = ComRedacao(300m, 600m);
        ClassificacaoDaOferta antes = Calcular(original);
        ClassificacaoDaOferta depois = Calcular(Corrigir(original, 900m));

        Participacao(antes, Helena).Situacao.Should().Be(SituacaoDaParticipacao.Eliminada);
        Posicoes(antes).Should().Equal((Fernanda, 1), (Leandro, 2));
        Participacao(depois, Helena).Nota!.Valor.Should().Be(660m);
        Posicoes(depois).Should().Equal((Fernanda, 1), (Helena, 2), (Leandro, 3));
    }

    [Fact]
    public void Calcular_NotaCorrigidaAbaixoDoMinimo_MantemEliminacao()
    {
        EdicaoDoEnemNaOferta original = ComRedacao(300m, 600m);
        ClassificacaoDaOferta depois = Calcular(Corrigir(original, 350m));

        Participacao(depois, Helena).Situacao.Should().Be(SituacaoDaParticipacao.Eliminada);
        Participacao(depois, Helena).Posicao.Should().BeNull();
        Posicoes(depois).Should().Equal((Fernanda, 1), (Leandro, 2));
    }

    private static EdicaoDoEnemNaOferta Corrigir(EdicaoDoEnemNaOferta original, decimal nota)
    {
        AvaliacaoVigente avaliacao = new(Identidade(Helena), Curso, "GRUPO", original.Edicao, SituacaoDaAvaliacao.Apurada, original.Media, original.Areas);
        AreaDaAvaliacao redacao = original.Areas.Single(static area => area.AreaCodigo == AreaDoEnem.Redacao);
        ResultadoDaReapuracaoDoEnem resultado = ReapuracaoDaNotaDoEnem.Apurar(avaliacao, avaliacao, [redacao with { Nota = nota }], Pesos, false);
        resultado.Situacao.Should().Be(SituacaoDaReapuracaoDoEnem.Apurada);
        return new(original.Edicao, original.Retorno, resultado.Media, resultado.Areas);
    }

    private static ClassificacaoDaOferta Calcular(EdicaoDoEnemNaOferta nota)
    {
        VagasDeclaradas vagas = Cursos(1, [new Linha("AC", 1)], Curso);
        RegrasDaClassificacaoDoProcesso regras = RegrasDaClassificacaoDoProcesso.Da(Avaliacao(Corte).Para(vagas), vagas);
        PessoaNoCalculo[] pessoas = [Pessoa(Fernanda, ComNota(700m)).Escolhendo(Curso), Pessoa(Helena, nota).Escolhendo(Curso), Pessoa(Leandro, ComNota(620m)).Escolhendo(Curso)];
        return ClassificacaoDoProcesso.Calcular(regras, pessoas).Should().BeOfType<ClassificacaoConcluida>().Which.Ofertas.Single();
    }

    private static ParticipacaoNaClassificacao Participacao(ClassificacaoDaOferta oferta, int pessoa) =>
        oferta.Participacoes.Single(participacao => participacao.InscricaoId == Identidade(pessoa));

    private static IEnumerable<(int Pessoa, int Posicao)> Posicoes(ClassificacaoDaOferta oferta) => oferta.Participacoes
        .Where(static participacao => participacao.Posicao is not null).OrderBy(static participacao => participacao.Posicao!.Posicao)
        .Select(static participacao => (Numero(participacao.InscricaoId), participacao.Posicao!.Posicao));
}
