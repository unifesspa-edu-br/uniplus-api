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

    [Fact]
    public void LinhaQueVale_DecisaoEmLinhaEliminadaComOutraConcorrente_AguardaDecisao()
    {
        Guid curso = Guid.NewGuid();
        LinhaDoConflito primeira = Linha(curso, Guid.NewGuid());
        LinhaDoConflito segunda = primeira with { NumeroDaLinha = 2, Notas = [new("REDACAO", 500, SituacaoDaProvaNoEnem.Presente)] };
        ConflitoDoRetornoDoInep conflito = ComDecisao(Conflito(primeira, curso, curso) with { Linhas = [primeira, segunda] }, primeira, curso);
        Criar(new ParametrosEliminacaoPorCorteEmAreaDoEnem("REDACAO", 400), Guid.Empty).LinhaQueVale(conflito, curso)
            .Should().Be(new LinhaQueValeNoCurso(null, DestinoDaLinhaNoCurso.AguardaDecisao));
    }

    [Theory(DisplayName = "Com todas as linhas eliminadas, as notas saem da linha escolhida pela banca; sem escolha, da linha de maior nota")]
    [InlineData(false, 2)]
    [InlineData(true, 1)]
    public void LinhaQueVale_TodasEliminadasComOuSemDecisao_NenhumaConcorre(bool decidida, int linhaDasNotas)
    {
        Guid curso = Guid.NewGuid();
        LinhaDoConflito primeira = Linha(curso, Guid.NewGuid());
        LinhaDoConflito segunda = primeira with { NumeroDaLinha = 2, Avaliacoes = [new(curso, "A", 5, 1)] };
        ConflitoDoRetornoDoInep conflito = Conflito(primeira, curso, curso) with { Linhas = [primeira, segunda] };
        if (decidida) conflito = ComDecisao(conflito, primeira, curso);
        LinhasQueConcorremNoCurso apuracao = Criar(new ParametrosEliminacaoPorCorteEmAreaDoEnem("REDACAO", 400), Guid.Empty);
        apuracao.LinhaQueVale(conflito, curso).Should().Be(new LinhaQueValeNoCurso(linhaDasNotas, DestinoDaLinhaNoCurso.NenhumaConcorre));
        apuracao.Pendente(conflito, curso).Should().BeFalse();
    }

    [Fact(DisplayName = "Com todas eliminadas, a escolha da banca em outro curso não vale neste")]
    public void LinhaQueVale_TodasEliminadasEDecisaoEmOutroCurso_SegueAIndicacao()
    {
        Guid curso = Guid.NewGuid(), outro = Guid.NewGuid();
        LinhaDoConflito primeira = Linha(curso, outro);
        LinhaDoConflito segunda = primeira with { NumeroDaLinha = 2, Avaliacoes = [new(curso, "A", 5, 1), new(outro, "B", 8, 1)] };
        ConflitoDoRetornoDoInep conflito = ComDecisao(Conflito(primeira, curso, outro) with { Linhas = [primeira, segunda] }, primeira, outro);
        LinhasQueConcorremNoCurso apuracao = Criar(new ParametrosEliminacaoPorCorteEmAreaDoEnem("REDACAO", 400), Guid.Empty);
        apuracao.LinhaQueVale(conflito, curso).NumeroDaLinha.Should().Be(2);
        apuracao.LinhaQueVale(conflito, outro).NumeroDaLinha.Should().Be(1);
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
        apuracao.LinhaQueVale(conflito, primeiro).Should().Be(new LinhaQueValeNoCurso(1, DestinoDaLinhaNoCurso.NenhumaConcorre));
        apuracao.LinhaQueVale(conflito, segundo).Should().Be(new LinhaQueValeNoCurso(null, DestinoDaLinhaNoCurso.AguardaDecisao));
    }

    [Fact]
    public void LinhaQueVale_DecisaoEmLinhaAprovadaPelaRegraDeEliminacao_RetornaLinhaDecidida()
    {
        Guid curso = Guid.NewGuid(), outro = Guid.NewGuid();
        LinhaDoConflito linha = Linha(curso, outro);
        ConflitoDoRetornoDoInep conflito = ComDecisao(Conflito(linha, curso, outro), linha, curso);
        LinhasQueConcorremNoCurso apuracao = Criar(new ParametrosEliminacaoPorCorteEmAreaDoEnem("REDACAO", 50), Guid.Empty);
        apuracao.LinhaQueVale(conflito, curso).Should().Be(new LinhaQueValeNoCurso(1, DestinoDaLinhaNoCurso.Vale));
        apuracao.Pendente(conflito, curso).Should().BeFalse();
    }

    [Fact]
    public void LinhaQueVale_DecisaoSomenteEmOutroCurso_AguardaDecisao()
    {
        Guid curso = Guid.NewGuid(), outro = Guid.NewGuid();
        LinhaDoConflito linha = Linha(curso, outro);
        ConflitoDoRetornoDoInep conflito = ComDecisao(Conflito(linha, curso, outro), linha, outro);
        LinhasQueConcorremNoCurso apuracao = Criar(null, Guid.Empty);
        apuracao.LinhaQueVale(conflito, curso).Should().Be(new LinhaQueValeNoCurso(null, DestinoDaLinhaNoCurso.AguardaDecisao));
        apuracao.Pendente(conflito, curso).Should().BeTrue();
    }

    [Fact]
    public void LinhaQueVale_LinhaDecididaAusente_AguardaDecisao()
    {
        Guid curso = Guid.NewGuid(), outro = Guid.NewGuid();
        LinhaDoConflito linha = Linha(curso, outro);
        ConflitoDoRetornoDoInep conflito = ComDecisao(Conflito(linha, curso, outro), linha with { NumeroDaLinha = 9 }, curso);
        LinhasQueConcorremNoCurso apuracao = Criar(null, Guid.Empty);
        apuracao.LinhaQueVale(conflito, curso).Should().Be(new LinhaQueValeNoCurso(null, DestinoDaLinhaNoCurso.AguardaDecisao));
        apuracao.Pendente(conflito, curso).Should().BeTrue();
    }

    [Fact]
    public void LinhaQueVale_NotaMinimaNaEtapa_DecisaoConcorreSoNoCursoQueNaoEliminaALinha()
    {
        Guid etapa = Guid.NewGuid(), primeiro = Guid.NewGuid(), segundo = Guid.NewGuid();
        LinhaDoConflito decidida = Linha(primeiro, segundo);
        LinhaDoConflito outra = decidida with { NumeroDaLinha = 2, Avaliacoes = [new(primeiro, "A", 10, 1), new(segundo, "B", 8, 1)] };
        ConflitoDoRetornoDoInep conflito = Conflito(decidida, primeiro, segundo) with { Linhas = [decidida, outra] };
        conflito = ComDecisao(ComDecisao(conflito, decidida, primeiro), decidida, segundo);
        LinhasQueConcorremNoCurso apuracao = Criar(new ParametrosEliminacaoPorNotaMinimaNaEtapa(etapa, 5), etapa);
        apuracao.LinhaQueVale(conflito, primeiro).Should().Be(new LinhaQueValeNoCurso(null, DestinoDaLinhaNoCurso.AguardaDecisao));
        apuracao.LinhaQueVale(conflito, segundo).Should().Be(new LinhaQueValeNoCurso(1, DestinoDaLinhaNoCurso.Vale));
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
