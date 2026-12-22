namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class LinhaQueValeNoCursoTests
{
    [Fact]
    public void LinhaQueVale_DecisaoEmLinhaConcorrente_RetornaLinhaDecidida()
    {
        Guid curso = Guid.NewGuid();
        LinhaDoConflito linha = Linha(curso, Guid.NewGuid());
        ConflitoDoRetornoDoInep conflito = ComDecisao(Conflito(linha, curso, curso), linha, curso);
        Criar(null, Guid.Empty).LinhaQueVale(conflito, curso).Should().Be(new LinhaQueValeNoCurso(1, DestinoDaLinhaNoCurso.Vale));
    }

    [Fact]
    public void LinhaQueVale_SemDecisaoComLinhaConcorrente_AguardaDecisao()
    {
        Guid curso = Guid.NewGuid();
        ConflitoDoRetornoDoInep conflito = Conflito(Linha(curso, Guid.NewGuid()), curso, curso);
        Criar(null, Guid.Empty).LinhaQueVale(conflito, curso).Should().Be(new LinhaQueValeNoCurso(null, DestinoDaLinhaNoCurso.AguardaDecisao));
    }

    [Theory]
    [InlineData(500, DestinoDaLinhaNoCurso.AguardaDecisao, null)]
    [InlineData(200, DestinoDaLinhaNoCurso.Vale, 1)]
    public void LinhaQueVale_DecisaoEmLinhaEliminada_ConsideraConcorrencia(int nota, DestinoDaLinhaNoCurso destino, int? numero)
    {
        Guid curso = Guid.NewGuid();
        LinhaDoConflito primeira = Linha(curso, Guid.NewGuid());
        LinhaDoConflito segunda = primeira with { NumeroDaLinha = 2, Notas = [new("REDACAO", nota, SituacaoDaProvaNoEnem.Presente)] };
        ConflitoDoRetornoDoInep conflito = ComDecisao(Conflito(primeira, curso, curso) with { Linhas = [primeira, segunda] }, primeira, curso);
        Criar(new ParametrosEliminacaoPorCorteEmAreaDoEnem("REDACAO", 400), Guid.Empty).LinhaQueVale(conflito, curso)
            .Should().Be(new LinhaQueValeNoCurso(numero, destino));
    }

    [Theory]
    [InlineData(200, 100, SituacaoDaProvaNoEnem.Presente, 1, DestinoDaLinhaNoCurso.Vale)]
    [InlineData(100, 100, SituacaoDaProvaNoEnem.Ausente, 1, DestinoDaLinhaNoCurso.Vale)]
    [InlineData(100, 100, SituacaoDaProvaNoEnem.Presente, 1, DestinoDaLinhaNoCurso.Vale)]
    public void LinhaQueVale_TodasEliminadasSemDecisao_ConsideraNotas(int nota, int outraNota, SituacaoDaProvaNoEnem situacao, int? numero, DestinoDaLinhaNoCurso destino)
    {
        Guid curso = Guid.NewGuid();
        LinhaDoConflito primeira = Linha(curso, Guid.NewGuid()) with { Notas = [new("REDACAO", nota, SituacaoDaProvaNoEnem.Presente)], Avaliacoes = [new(curso, "A", nota, 1)] };
        LinhaDoConflito segunda = primeira with { NumeroDaLinha = 2, Notas = [new("REDACAO", outraNota, situacao)], Avaliacoes = [new(curso, "A", outraNota, 1)] };
        ConflitoDoRetornoDoInep conflito = Conflito(primeira, curso, curso) with { Linhas = [primeira, segunda] };
        Criar(new ParametrosEliminacaoPorCorteEmAreaDoEnem("REDACAO", 400), Guid.Empty).LinhaQueVale(conflito, curso)
            .Should().Be(new LinhaQueValeNoCurso(numero, destino));
    }

    [Fact]
    public void LinhaQueVale_DuasLinhasSemRegraOuDecisao_AguardaDecisao()
    {
        Guid curso = Guid.NewGuid();
        LinhaDoConflito primeira = Linha(curso, Guid.NewGuid());
        ConflitoDoRetornoDoInep conflito = Conflito(primeira, curso, curso) with { Linhas = [primeira, primeira with { NumeroDaLinha = 2 }] };
        Criar(null, Guid.Empty).LinhaQueVale(conflito, curso).Should().Be(new LinhaQueValeNoCurso(null, DestinoDaLinhaNoCurso.AguardaDecisao));
    }

    [Fact]
    public void LinhaQueVale_CursoSemAvaliacao_NaoTemLinha()
    {
        Guid curso = Guid.NewGuid();
        ConflitoDoRetornoDoInep conflito = Conflito(Linha(curso, Guid.NewGuid()), curso, curso);
        Criar(null, Guid.Empty).LinhaQueVale(conflito, Guid.NewGuid()).Should().Be(new LinhaQueValeNoCurso(null, DestinoDaLinhaNoCurso.SemLinha));
    }

    [Fact]
    public void LinhaQueVale_EliminacaoPorCurso_ResultadosDiferentes()
    {
        Guid etapa = Guid.NewGuid(), primeiro = Guid.NewGuid(), segundo = Guid.NewGuid();
        ConflitoDoRetornoDoInep conflito = Conflito(Linha(primeiro, segundo), primeiro, segundo);
        LinhasQueConcorremNoCurso apuracao = Criar(new ParametrosEliminacaoPorNotaMinimaNaEtapa(etapa, 5), etapa);
        apuracao.LinhaQueVale(conflito, primeiro).Should().Be(new LinhaQueValeNoCurso(1, DestinoDaLinhaNoCurso.Vale));
        apuracao.LinhaQueVale(conflito, segundo).Should().Be(new LinhaQueValeNoCurso(null, DestinoDaLinhaNoCurso.AguardaDecisao));
    }

    [Fact]
    public void LinhaQueVale_EmpateComOrdemInvertida_MantemNotasEscolhidas()
    {
        Guid curso = Guid.NewGuid();
        LinhaDoConflito primeira = Linha(curso, Guid.NewGuid()) with { Notas = [new("REDACAO", 100, SituacaoDaProvaNoEnem.Presente), new("MATEMATICA", 100, SituacaoDaProvaNoEnem.Presente)] };
        LinhaDoConflito segunda = primeira with { NumeroDaLinha = 2, Notas = [new("REDACAO", 100, SituacaoDaProvaNoEnem.Ausente), new("MATEMATICA", 100, SituacaoDaProvaNoEnem.Presente)] };
        ConflitoDoRetornoDoInep conflito = Conflito(primeira, curso, curso) with { Linhas = [primeira, segunda] };
        LinhasQueConcorremNoCurso apuracao = Criar(new ParametrosEliminacaoPorCorteEmAreaDoEnem("REDACAO", 400), Guid.Empty);
        int? numero = apuracao.LinhaQueVale(conflito, curso).NumeroDaLinha;
        int? invertido = apuracao.LinhaQueVale(conflito with { Linhas = [segunda, primeira] }, curso).NumeroDaLinha;
        conflito.Linhas.Single(linha => linha.NumeroDaLinha == numero).Notas.Should().Equal(conflito.Linhas.Single(linha => linha.NumeroDaLinha == invertido).Notas);
    }

    private static ConflitoDoRetornoDoInep ComDecisao(ConflitoDoRetornoDoInep conflito, LinhaDoConflito linha, Guid curso) =>
        conflito with { Decisoes = [.. conflito.Decisoes, new(Guid.NewGuid(), curso, linha.Id, linha.NumeroDaLinha, null, DateTimeOffset.UnixEpoch, TextoSensivelCifrado.Reidratar([1]))] };

    private static LinhasQueConcorremNoCurso Criar(ParametrosRegraEliminacao? parametros, Guid etapa)
    {
        ConfiguracaoPublicada original = VersoesPublicadasDeTeste.Versao([], []);
        ConfiguracaoClassificacao? classificacao = parametros is null ? null : Classificacao(parametros);
        ConfiguracaoPublicada configuracao = new(original.Cronograma, new AvaliacaoDeclarada([], [], classificacao), original.Vagas,
            original.Exigencias, original.Coleta, original.DivulgacaoETaxa, original.IdentificadorLegivel);
        return LinhasQueConcorremNoCurso.De(configuracao, etapa, 2024);
    }

    private static ConfiguracaoClassificacao Classificacao(ParametrosRegraEliminacao parametros)
    {
        ReferenciaRegra referencia = ReferenciaRegra.De(parametros.RegraCorrespondente().Codigo(), "v1", new string('a', 64));
        RegraEliminacao regra = RegraEliminacao.Criar(referencia, parametros).Value!;
        return ConfiguracaoClassificacao.Criar(ApoioDaConfiguracaoClassificacao.DeclaracaoEnemLocal() with { RegrasEliminacao = [regra] }).Value!;
    }

    private static LinhaDoConflito Linha(Guid primeiro, Guid segundo) => new(Guid.NewGuid(), 1, "1",
        [new("REDACAO", 100, SituacaoDaProvaNoEnem.Presente)], [new(primeiro, "A", 4, 1), new(segundo, "B", 8, 1)]);

    private static ConflitoDoRetornoDoInep Conflito(LinhaDoConflito linha, Guid primeiro, Guid segundo) =>
        new(Guid.NewGuid(), Guid.NewGuid(), new(Guid.NewGuid(), null, Guid.NewGuid(), null, null), true, [primeiro, segundo], [linha], []);
}
