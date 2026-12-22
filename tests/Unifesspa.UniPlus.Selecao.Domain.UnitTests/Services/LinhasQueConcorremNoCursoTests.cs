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

public sealed class LinhasQueConcorremNoCursoTests
{
    [Fact]
    public void Apurar_ZeroPresenteEAusencia_LevaSituacaoParaIndicacao()
    {
        Guid curso = Guid.NewGuid();
        LinhaDoConflito presente = Linha(curso, Guid.NewGuid()) with
        { Notas = [new("REDACAO", 0, SituacaoDaProvaNoEnem.Presente)], Avaliacoes = [new(curso, "A", 0, 1)] };
        LinhaDoConflito ausente = presente with { NumeroDaLinha = 2, Notas = [new("REDACAO", 0, SituacaoDaProvaNoEnem.Ausente)] };
        ConflitoDoRetornoDoInep conflito = Conflito(presente, curso, curso) with { Linhas = [ausente, presente] };
        LinhaComValorNoCurso[] valores = [.. Criar(null, Guid.Empty).Apurar(conflito, curso).Select(l => l.Valor)];
        IndicacaoDaLinhaPorCurso.Indicar(valores, []).NumeroDaLinhaIndicada.Should().Be(1);
    }

    [Fact]
    public void Apurar_EliminacaoPorArea_AplicaATodosOsCursos()
    {
        Guid primeiro = Guid.NewGuid(), segundo = Guid.NewGuid();
        LinhaDoConflito linha = Linha(primeiro, segundo);
        LinhasQueConcorremNoCurso apuracao = Criar(new ParametrosEliminacaoPorCorteEmAreaDoEnem("REDACAO", 400), Guid.Empty);
        ConflitoDoRetornoDoInep conflito = Conflito(linha, primeiro, segundo);
        apuracao.Apurar(conflito, primeiro).Single().Eliminada.Should().BeTrue();
        apuracao.Apurar(conflito, segundo).Single().Eliminada.Should().BeTrue();
    }

    [Fact]
    public void Apurar_NotaMinimaNaEtapa_EliminaSomenteNoCursoAbaixoDoMinimo()
    {
        Guid etapa = Guid.NewGuid(), primeiro = Guid.NewGuid(), segundo = Guid.NewGuid();
        LinhasQueConcorremNoCurso apuracao = Criar(new ParametrosEliminacaoPorNotaMinimaNaEtapa(etapa, 5), etapa);
        ConflitoDoRetornoDoInep conflito = Conflito(Linha(primeiro, segundo), primeiro, segundo);
        apuracao.Apurar(conflito, primeiro).Single().Eliminada.Should().BeTrue();
        apuracao.Apurar(conflito, segundo).Single().Eliminada.Should().BeFalse();
    }

    [Fact]
    public void Apurar_SemAvaliacaoNoCurso_NaoIncluiLinha()
    {
        Guid primeiro = Guid.NewGuid(), segundo = Guid.NewGuid();
        LinhaDoConflito avaliada = Linha(primeiro, segundo);
        LinhaDoConflito semAvaliacao = avaliada with { Id = Guid.NewGuid(), NumeroDaLinha = 2, Avaliacoes = [] };
        ConflitoDoRetornoDoInep conflito = Conflito(avaliada, primeiro, segundo) with { Linhas = [avaliada, semAvaliacao] };
        Criar(null, Guid.Empty).Apurar(conflito, primeiro).Select(l => l.Valor.NumeroDaLinha).Should().Equal(1);
    }

    [Fact]
    public void Apurar_SemRegrasDeClassificacao_NaoEliminaLinha()
    {
        Guid primeiro = Guid.NewGuid(), segundo = Guid.NewGuid();
        ConflitoDoRetornoDoInep conflito = Conflito(Linha(primeiro, segundo), primeiro, segundo);
        Criar(null, Guid.Empty).Apurar(conflito, primeiro).Single().Eliminada.Should().BeFalse();
    }

    [Fact]
    public void Pendente_SemDecisaoComLinha_True()
    {
        Guid curso = Guid.NewGuid();
        Criar(null, Guid.Empty).Pendente(Conflito(Linha(curso, Guid.NewGuid()), curso, Guid.NewGuid()), curso).Should().BeTrue();
    }

    [Fact]
    public void Pendente_ComDecisao_False()
    {
        Guid curso = Guid.NewGuid();
        Guid outro = Guid.NewGuid();
        LinhaDoConflito linha = Linha(curso, outro);
        ConflitoDoRetornoDoInep conflito = Conflito(linha, curso, outro) with
        { Decisoes = [new(Guid.NewGuid(), curso, linha.Id, 1, null, DateTimeOffset.UnixEpoch, TextoSensivelCifrado.Reidratar([1]))] };
        Criar(null, Guid.Empty).Pendente(conflito, curso).Should().BeFalse();
    }

    [Fact]
    public void Pendente_TodasEliminadas_False()
    {
        Guid curso = Guid.NewGuid();
        ConflitoDoRetornoDoInep conflito = Conflito(Linha(curso, Guid.NewGuid()), curso, Guid.NewGuid());
        Criar(new ParametrosEliminacaoPorCorteEmAreaDoEnem("REDACAO", 400), Guid.Empty).Pendente(conflito, curso).Should().BeFalse();
    }

    [Fact]
    public void ConflitoPendente_VigenteSemLinhas_True()
    {
        Guid curso = Guid.NewGuid();
        ConflitoDoRetornoDoInep conflito = Conflito(Linha(curso, Guid.NewGuid()), curso, Guid.NewGuid()) with { Linhas = [] };
        Criar(null, Guid.Empty).ConflitoPendente(conflito).Should().BeTrue();
    }

    [Fact]
    public void ConflitoPendente_UmCursoPendente_True()
    {
        Guid curso = Guid.NewGuid(), outro = Guid.NewGuid();
        ConflitoDoRetornoDoInep conflito = Conflito(Linha(curso, outro), curso, outro) with
        { Decisoes = [new(Guid.NewGuid(), curso, Guid.NewGuid(), 1, null, DateTimeOffset.UnixEpoch, TextoSensivelCifrado.Reidratar([1]))] };
        Criar(null, Guid.Empty).ConflitoPendente(conflito).Should().BeTrue();
    }

    [Fact]
    public void ConflitoPendente_NenhumCursoPendente_False()
    {
        Guid curso = Guid.NewGuid();
        ConflitoDoRetornoDoInep conflito = Conflito(Linha(curso, Guid.NewGuid()), curso, Guid.NewGuid());
        Criar(new ParametrosEliminacaoPorCorteEmAreaDoEnem("REDACAO", 400), Guid.Empty).ConflitoPendente(conflito).Should().BeFalse();
    }

    [Theory]
    [InlineData(500, true)]
    [InlineData(200, false)]
    public void Pendente_DecisaoEmLinhaEliminada_ConsideraOutraLinha(int nota, bool esperado)
    {
        Guid curso = Guid.NewGuid();
        LinhaDoConflito primeira = Linha(curso, Guid.NewGuid());
        LinhaDoConflito segunda = primeira with { Id = Guid.NewGuid(), NumeroDaLinha = 2, Notas = [new("REDACAO", nota, SituacaoDaProvaNoEnem.Presente)] };
        ConflitoDoRetornoDoInep conflito = Conflito(primeira, curso, curso) with
        { CursosAtuais = [curso], Linhas = [primeira, segunda], Decisoes = [new(Guid.NewGuid(), curso, primeira.Id, 1, null, DateTimeOffset.UnixEpoch, TextoSensivelCifrado.Reidratar([1]))] };
        LinhasQueConcorremNoCurso apuracao = Criar(new ParametrosEliminacaoPorCorteEmAreaDoEnem("REDACAO", 400), Guid.Empty);
        apuracao.Pendente(conflito, curso).Should().Be(esperado);
    }


    [Fact]
    public void DecisaoConcorre_LinhaNaoEliminada_Concorre()
    {
        Guid curso = Guid.NewGuid(), outro = Guid.NewGuid();
        LinhaDoConflito linha = Linha(curso, outro);
        ConflitoDoRetornoDoInep conflito = ComDecisao(Conflito(linha, curso, outro), linha, curso);
        Criar(new ParametrosEliminacaoPorCorteEmAreaDoEnem("REDACAO", 50), Guid.Empty).DecisaoConcorre(conflito, curso).Should().BeTrue();
    }

    [Fact]
    public void DecisaoConcorre_LinhaEliminada_NaoConcorre()
    {
        Guid curso = Guid.NewGuid(), outro = Guid.NewGuid();
        LinhaDoConflito linha = Linha(curso, outro);
        ConflitoDoRetornoDoInep conflito = ComDecisao(Conflito(linha, curso, outro), linha, curso);
        Criar(new ParametrosEliminacaoPorCorteEmAreaDoEnem("REDACAO", 400), Guid.Empty).DecisaoConcorre(conflito, curso).Should().BeFalse();
    }

    [Fact]
    public void DecisaoConcorre_SemRegraDeEliminacao_Concorre()
    {
        Guid curso = Guid.NewGuid(), outro = Guid.NewGuid();
        LinhaDoConflito linha = Linha(curso, outro);
        Criar(null, Guid.Empty).DecisaoConcorre(ComDecisao(Conflito(linha, curso, outro), linha, curso), curso).Should().BeTrue();
    }

    [Fact]
    public void DecisaoConcorre_SemDecisaoNoCurso_NaoConcorre()
    {
        Guid curso = Guid.NewGuid(), outro = Guid.NewGuid();
        LinhaDoConflito linha = Linha(curso, outro);
        Criar(null, Guid.Empty).DecisaoConcorre(ComDecisao(Conflito(linha, curso, outro), linha, outro), curso).Should().BeFalse();
    }

    [Fact]
    public void DecisaoConcorre_NotaMinimaNaEtapa_ConsideraCadaCurso()
    {
        Guid etapa = Guid.NewGuid(), primeiro = Guid.NewGuid(), segundo = Guid.NewGuid();
        LinhaDoConflito linha = Linha(primeiro, segundo);
        ConflitoDoRetornoDoInep conflito = ComDecisao(ComDecisao(Conflito(linha, primeiro, segundo), linha, primeiro), linha, segundo);
        LinhasQueConcorremNoCurso apuracao = Criar(new ParametrosEliminacaoPorNotaMinimaNaEtapa(etapa, 5), etapa);
        apuracao.DecisaoConcorre(conflito, primeiro).Should().BeFalse();
        apuracao.DecisaoConcorre(conflito, segundo).Should().BeTrue();
    }

    [Theory]
    [InlineData(500, true)]
    [InlineData(200, false)]
    public void DecisaoConcorre_LinhaDecididaEliminada_ConsideraPendenciaDasDemais(int nota, bool pendente)
    {
        Guid curso = Guid.NewGuid(), outro = Guid.NewGuid();
        LinhaDoConflito primeira = Linha(curso, outro);
        LinhaDoConflito segunda = primeira with { NumeroDaLinha = 2, Notas = [new("REDACAO", nota, SituacaoDaProvaNoEnem.Presente)] };
        ConflitoDoRetornoDoInep conflito = ComDecisao(Conflito(primeira, curso, outro) with { Linhas = [primeira, segunda] }, primeira, curso);
        LinhasQueConcorremNoCurso apuracao = Criar(new ParametrosEliminacaoPorCorteEmAreaDoEnem("REDACAO", 400), Guid.Empty);
        apuracao.Pendente(conflito, curso).Should().Be(pendente);
        apuracao.DecisaoConcorre(conflito, curso).Should().BeFalse();
    }

    [Fact]
    public void DecisaoConcorre_LinhaDecididaAusente_NaoConcorre()
    {
        Guid curso = Guid.NewGuid(), outro = Guid.NewGuid();
        LinhaDoConflito linha = Linha(curso, outro);
        ConflitoDoRetornoDoInep conflito = ComDecisao(Conflito(linha, curso, outro), linha, curso);
        LinhasQueConcorremNoCurso.DecisaoConcorre(conflito, curso, []).Should().BeFalse();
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
