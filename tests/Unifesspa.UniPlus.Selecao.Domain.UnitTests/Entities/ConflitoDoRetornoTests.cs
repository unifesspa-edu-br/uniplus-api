namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ConflitoDoRetornoTests
{
    private static ResultadoDaAreaNoRetorno[] Areas() =>
        [.. AreaDoEnem.Todas.Select(a => new ResultadoDaAreaNoRetorno(a, 600m, SituacaoDaProvaNoEnem.Presente))];

    private static LinhaEmConflito Linha(int numero = 1) => new(numero, "240000000001", Areas());

    private static AvaliacaoDoConflito Avaliacao() => AvaliacaoDoConflito.Criar(Guid.CreateVersion7(), Guid.CreateVersion7(),
        new(Guid.CreateVersion7(), 1, Guid.CreateVersion7(), "TECNOLOGICA", new(600m, 1m)));

    [Fact]
    public void Criar_LinhaValida_GuardaCincoNotas()
    {
        LinhaDoConflitoDoRetorno linha = LinhaDoConflitoDoRetorno.Criar(Guid.CreateVersion7(), Linha());
        linha.Notas.Should().HaveCount(5);
        linha.Notas.Select(n => n.AreaCodigo).Should().BeEquivalentTo(AreaDoEnem.Todas);
        linha.Notas.Should().OnlyContain(n => n.LinhaDoConflitoId == linha.Id && n.Nota == 600m);
    }

    [Fact]
    public void Criar_NumeroDaLinhaMenorQueUm_Recusa()
    {
        Action criar = () => LinhaDoConflitoDoRetorno.Criar(Guid.CreateVersion7(), Linha(0));
        criar.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Theory]
    [InlineData("123")]
    [InlineData("12345678901a")]
    public void Criar_NumeroDeInscricaoInvalido_Recusa(string numero)
    {
        Action criar = () => LinhaDoConflitoDoRetorno.Criar(Guid.CreateVersion7(), Linha() with { NumeroDeInscricaoNoEnem = numero });
        criar.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Criar_AreaFaltando_Recusa()
    {
        Action criar = () => LinhaDoConflitoDoRetorno.Criar(Guid.CreateVersion7(), Linha() with { Areas = Areas()[..4] });
        criar.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Criar_AreaRepetida_Recusa()
    {
        ResultadoDaAreaNoRetorno[] areas = Areas();
        areas[1] = areas[0];
        Action criar = () => LinhaDoConflitoDoRetorno.Criar(Guid.CreateVersion7(), Linha() with { Areas = areas });
        criar.Should().Throw<ArgumentException>();
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(1001)]
    public void Criar_NotaForaDoIntervalo_Recusa(int nota)
    {
        Action criar = () => NotaDaLinhaDoConflito.Criar(Guid.CreateVersion7(), Areas()[0] with { Nota = nota });
        criar.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Theory]
    [InlineData(-1, 1)]
    [InlineData(0, 0)]
    [InlineData(0, -1)]
    public void Criar_MediaInvalida_Recusa(int soma, int pesos)
    {
        Action criar = () => _ = new MediaPonderada(soma, pesos);
        criar.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Conflito_ComDuasLinhas_CriaLinhasNaOrdem()
    {
        OcorrenciaDoLoteDeNotas ocorrencia = OcorrenciaDoLoteDeNotas.Conflito(Guid.CreateVersion7(), new(Guid.CreateVersion7(), [Linha(3), Linha(2)]), []);
        ocorrencia.NumerosDasLinhas.Should().Equal(3, 2);
        ocorrencia.LinhasDoConflito.Select(l => l.NumeroDaLinha).Should().Equal(3, 2);
        ocorrencia.LinhasDoConflito.Should().OnlyContain(l => l.OcorrenciaId == ocorrencia.Id);
    }

    [Fact]
    public void Conflito_AvaliacaoDeOutraInscricao_Recusa()
    {
        ConflitoDeLinhas conflito = new(Guid.CreateVersion7(), [Linha(1), Linha(2)]);
        AvaliacaoDaLinhaEmConflito avaliacao = new(Guid.CreateVersion7(), 1, Guid.CreateVersion7(), "TECNOLOGICA", new(600m, 1m));
        Action criar = () => OcorrenciaDoLoteDeNotas.Conflito(Guid.CreateVersion7(), conflito, [avaliacao]);
        criar.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Conflito_AvaliacaoDeOutraLinha_Recusa()
    {
        ConflitoDeLinhas conflito = new(Guid.CreateVersion7(), [Linha(1), Linha(2)]);
        AvaliacaoDaLinhaEmConflito avaliacao = new(conflito.InscricaoId, 3, Guid.CreateVersion7(), "TECNOLOGICA", new(600m, 1m));
        Action criar = () => OcorrenciaDoLoteDeNotas.Conflito(Guid.CreateVersion7(), conflito, [avaliacao]);
        criar.Should().Throw<ArgumentException>();
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(1, false)]
    [InlineData(2, false)]
    [InlineData(3, true)]
    public void Conflito_CursosDasAvaliacoes_ConfereTodasAsLinhas(int situacao, bool aceito)
    {
        ConflitoDeLinhas conflito = new(Guid.CreateVersion7(), [Linha(1), Linha(2)]);
        List<AvaliacaoDaLinhaEmConflito> avaliacoes = AvaliacoesDosCursos(conflito, situacao);
        Action criar = () => OcorrenciaDoLoteDeNotas.Conflito(Guid.CreateVersion7(), conflito, avaliacoes);
        if (aceito)
        {
            criar.Should().NotThrow();
        }
        else
        {
            criar.Should().Throw<ArgumentException>().WithMessage("Todas as linhas do conflito devem ser avaliadas nos mesmos cursos.*");
        }
    }

    private static List<AvaliacaoDaLinhaEmConflito> AvaliacoesDosCursos(ConflitoDeLinhas conflito, int situacao)
    {
        Guid primeiroCurso = Guid.CreateVersion7();
        Guid segundoCurso = Guid.CreateVersion7();
        List<AvaliacaoDaLinhaEmConflito> avaliacoes = [];
        if (situacao != 3)
            avaliacoes.Add(new(conflito.InscricaoId, 1, primeiroCurso, "TECNOLOGICA", new(600m, 1m)));
        if (situacao == 0)
        {
            avaliacoes.Add(new(conflito.InscricaoId, 1, segundoCurso, "TECNOLOGICA", new(600m, 1m)));
            avaliacoes.Add(new(conflito.InscricaoId, 2, primeiroCurso, "TECNOLOGICA", new(600m, 1m)));
        }
        if (situacao is 0 or 2)
            avaliacoes.Add(new(conflito.InscricaoId, 2, segundoCurso, "TECNOLOGICA", new(600m, 1m)));
        return avaliacoes;
    }

    [Fact]
    public void LinhaSemInscrito_SemConflito_NaoTemLinhasDeConflito()
    {
        OcorrenciaDoLoteDeNotas ocorrencia = OcorrenciaDoLoteDeNotas.LinhaSemInscrito(Guid.CreateVersion7(), 1, "***.456.789-**", null, null);
        ocorrencia.LinhasDoConflito.Should().BeEmpty();
        ocorrencia.NumerosDasLinhas.Should().Equal(1);
    }

    [Fact]
    public void Criar_EntradaValida_DevolveDadosDoRegistro()
    {
        AvaliacaoDoConflito avaliacao = Avaliacao();
        Guid versao = Guid.CreateVersion7();
        Guid banca = Guid.CreateVersion7();
        TextoSensivelCifrado texto = TextoSensivelCifrado.Reidratar([1, 2]);
        AutoriaDoRegistro autoria = new("conta", "Nome", DateTimeOffset.UtcNow);
        DecisaoDoConflitoDoInep registro = DecisaoDoConflitoDoInep.Registrar(avaliacao, versao, banca, texto, autoria, null).Value!;
        DecisaoDoConflitoDoInep criada = DecisaoDoConflitoDoInep.Criar(avaliacao, versao, banca, texto, autoria, null);
        criada.Should().BeEquivalentTo(registro, opcoes => opcoes.Excluding(decisao => decisao.Id));
    }

    [Fact]
    public void Criar_VersaoDeConfiguracaoVazia_LancaMesmaExcecaoDeRegistrar()
    {
        AvaliacaoDoConflito avaliacao = Avaliacao();
        Guid banca = Guid.CreateVersion7();
        TextoSensivelCifrado texto = TextoSensivelCifrado.Reidratar([1]);
        AutoriaDoRegistro autoria = new("conta", null, DateTimeOffset.UtcNow);
        Action registrar = () => DecisaoDoConflitoDoInep.Registrar(avaliacao, Guid.Empty, banca, texto, autoria, null);
        Action criar = () => DecisaoDoConflitoDoInep.Criar(avaliacao, Guid.Empty, banca, texto, autoria, null);
        registrar.Should().Throw<ArgumentOutOfRangeException>().Which.ParamName.Should().Be("versaoConfiguracaoId");
        criar.Should().Throw<ArgumentOutOfRangeException>().Which.ParamName.Should().Be("versaoConfiguracaoId");
    }

    [Fact]
    public void Registrar_PrimeiraDecisao_GuardaDadosDaAvaliacaoEAutoria()
    {
        AvaliacaoDoConflito avaliacao = Avaliacao();
        Guid versao = Guid.CreateVersion7();
        Guid banca = Guid.CreateVersion7();
        AutoriaDoRegistro autoria = new("conta", "Nome", new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
        TextoSensivelCifrado texto = TextoSensivelCifrado.Reidratar([1, 2]);
        DecisaoDoConflitoDoInep decisao = DecisaoDoConflitoDoInep.Registrar(avaliacao, versao, banca, texto, autoria, null).Value!;
        decisao.OcorrenciaId.Should().Be(avaliacao.OcorrenciaId);
        decisao.LinhaDoConflitoId.Should().Be(avaliacao.LinhaDoConflitoId);
        decisao.OfertaCursoId.Should().Be(avaliacao.OfertaCursoId);
        decisao.VersaoConfiguracaoId.Should().Be(versao);
        decisao.BancaId.Should().Be(banca);
        decisao.SubstituiId.Should().BeNull();
    }
    [Fact]
    public void Registrar_AutoriaEJustificativa_GuardaOsValores()
    {
        AutoriaDoRegistro autoria = new("conta", "Nome", new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
        TextoSensivelCifrado texto = TextoSensivelCifrado.Reidratar([1, 2]);
        DecisaoDoConflitoDoInep decisao = DecisaoDoConflitoDoInep.Registrar(Avaliacao(), Guid.CreateVersion7(), Guid.CreateVersion7(), texto, autoria, null).Value!;
        decisao.Justificativa.Should().BeSameAs(texto);
        decisao.DecididoPor.Should().Be(autoria.RegistradoPor);
        decisao.DecididoPorNome.Should().Be(autoria.RegistradoPorNome);
        decisao.DecididoEm.Should().Be(autoria.RegistradoEm);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void Registrar_IdentificadorObrigatorioVazio_Recusa(int campo)
    {
        Guid versao = campo == 0 ? Guid.Empty : Guid.CreateVersion7();
        Guid banca = campo == 1 ? Guid.Empty : Guid.CreateVersion7();
        Guid? substitui = campo == 2 ? Guid.Empty : null;
        Action registrar = () => DecisaoDoConflitoDoInep.Registrar(Avaliacao(), versao, banca, TextoSensivelCifrado.Reidratar([1]), new("conta", null, DateTimeOffset.UtcNow), substitui);
        registrar.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Registrar_DataAusente_Recusa()
    {
        Action registrar = () => DecisaoDoConflitoDoInep.Registrar(Avaliacao(), Guid.CreateVersion7(), Guid.CreateVersion7(), TextoSensivelCifrado.Reidratar([1]), new("conta", null, default), null);
        registrar.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void AcrescentarAvaliacao_DaLinha_GuardaAvaliacao()
    {
        LinhaDoConflitoDoRetorno linha = LinhaDoConflitoDoRetorno.Criar(Guid.CreateVersion7(), Linha());
        linha.AcrescentarAvaliacao(new(Guid.CreateVersion7(), 1, Guid.CreateVersion7(), "TECNOLOGICA", new(600m, 1m)));
        linha.Avaliacoes.Should().ContainSingle().Which.LinhaDoConflitoId.Should().Be(linha.Id);
    }
    [Fact]
    public void AcrescentarAvaliacao_CursoRepetido_Recusa()
    {
        LinhaDoConflitoDoRetorno linha = LinhaDoConflitoDoRetorno.Criar(Guid.CreateVersion7(), Linha());
        AvaliacaoDaLinhaEmConflito avaliacao = new(Guid.CreateVersion7(), 1, Guid.CreateVersion7(), "TECNOLOGICA", new(600m, 1m));
        linha.AcrescentarAvaliacao(avaliacao);
        Action acrescentar = () => linha.AcrescentarAvaliacao(avaliacao);
        acrescentar.Should().Throw<ArgumentException>().WithMessage("A linha já tem avaliação neste curso.*");
        linha.Avaliacoes.Should().ContainSingle();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void Registrar_ArgumentoObrigatorioAusente_Recusa(int campo)
    {
        AvaliacaoDoConflito? avaliacao = campo == 0 ? null : Avaliacao();
        TextoSensivelCifrado? texto = campo == 1 ? null : TextoSensivelCifrado.Reidratar([1]);
        AutoriaDoRegistro? autoria = campo == 2 ? null : new("conta", null, DateTimeOffset.UnixEpoch);
        Action registrar = () => DecisaoDoConflitoDoInep.Registrar(avaliacao!, Guid.CreateVersion7(), Guid.CreateVersion7(), texto!, autoria!, null);
        registrar.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Registrar_Substituicao_GuardaDecisaoAnterior()
    {
        Guid anterior = Guid.CreateVersion7();
        DecisaoDoConflitoDoInep decisao = DecisaoDoConflitoDoInep.Registrar(Avaliacao(), Guid.CreateVersion7(), Guid.CreateVersion7(), TextoSensivelCifrado.Reidratar([1]), new("conta", null, DateTimeOffset.UnixEpoch), anterior).Value!;
        decisao.SubstituiId.Should().Be(anterior);
    }
}
