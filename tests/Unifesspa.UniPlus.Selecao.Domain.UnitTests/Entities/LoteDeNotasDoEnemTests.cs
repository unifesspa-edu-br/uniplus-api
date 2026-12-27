namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// O lote de importação e os lançamentos: as cinco áreas, a faixa da nota e os totais derivados do
/// cruzamento.
/// </summary>
public sealed class LoteDeNotasDoEnemTests
{
    private static readonly string Hash = new('a', 64);

    private static ResultadoDaAreaNoRetorno[] Areas() =>
    [
        .. AreaDoEnem.Todas.Select(a => new ResultadoDaAreaNoRetorno(a, 600m, SituacaoDaProvaNoEnem.Presente)),
    ];

    private static ResultadoDoCruzamento Cruzamento() => new(
        [new InscritoComNota(Guid.CreateVersion7(), "240000000001", Areas()), new InscritoComNota(Guid.CreateVersion7(), "240000000002", Areas())],
        [new(5, "***.456.789-**", null, null), new(6, "***.456.789-**", null, null), new(7, "***.456.789-**", null, null)],
        [new ConflitoDeLinhas(Guid.CreateVersion7(), LotesDoEnemDeTeste.LinhasEmConflito(Areas(), 3, 4))]);

    private static LoteDeNotasDoEnem Registrar(ResultadoDoCruzamento cruzamento, int totalDeLinhas = 20, DateTimeOffset? em = null, string arquivoHash = "", IReadOnlyList<AvaliacaoApurada>? avaliacoes = null) =>
        LoteDeNotasDoEnem.Registrar(
            new(Guid.CreateVersion7(), Guid.CreateVersion7(), "2025"),
            new("INEP_ENEM_RETORNO", "v1", Hash, arquivoHash.Length == 0 ? Hash : arquivoHash),
            new("conta-admin", null, em ?? new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero)), totalDeLinhas,
            Guid.CreateVersion7(), cruzamento, new(avaliacoes ?? [], []));

    [Fact(DisplayName = "os totais saem do cruzamento e cada inscrito com nota gera cinco lançamentos")]
    public void Registrar_TotaisBatemComOCruzamento()
    {
        LoteDeNotasDoEnem lote = Registrar(Cruzamento());

        lote.TotalDeInscritosComNota.Should().Be(2);
        lote.TotalDeLancamentos.Should().Be(10);
        lote.TotalDeInscritosAtualizados.Should().Be(3);
        lote.TotalDeLinhasSemInscrito.Should().Be(3);
        lote.TotalDeInscritosEmConflito.Should().Be(1);
        lote.Lancamentos.Should().HaveCount(10).And.OnlyContain(l => l.OrigemDeImportacao!.LoteId == lote.Id && l.EtapaProcessoId == lote.EtapaProcessoId);
        lote.Inscritos.Should().HaveCount(2);
        lote.Ocorrencias.Should().HaveCount(3 + 1);
    }

    [Fact(DisplayName = "total de linhas menor que o das linhas explicadas pelo cruzamento é recusado")]
    public void Registrar_TotalDeLinhasIncoerente_Recusa()
    {
        Action registrar = () => Registrar(Cruzamento(), totalDeLinhas: 5);

        registrar.Should().Throw<ArgumentException>();
    }

    [Theory(DisplayName = "lançamento fora das cinco áreas ou da faixa de 0 a 1000 é recusado")]
    [InlineData("HISTORIA", 500)]
    [InlineData("MATEMATICA", -0.1)]
    [InlineData("MATEMATICA", 1000.1)]
    public void LancamentoDeNota_ForaDaRegra_Recusa(string item, double nota)
    {
        Action registrar = () => LancamentoDeNota.Registrar(
            Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), item, (decimal)nota, SituacaoDaProvaNoEnem.Presente);

        registrar.Should().Throw<ArgumentException>();
    }

    [Theory(DisplayName = "lançamento aceita as notas de borda 0 e 1000")]
    [InlineData(0)]
    [InlineData(1000)]
    public void LancamentoDeNota_NotasDeBorda_Aceita(double nota)
    {
        LancamentoDeNota lancamento = LancamentoDeNota.Registrar(
            Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), AreaDoEnem.Redacao, (decimal)nota, SituacaoDaProvaNoEnem.Ausente);

        lancamento.Nota.Should().Be((decimal)nota);
    }

    [Fact]
    public void Registrar_NotaComQuatroCasas_PreservaValor()
    {
        LancamentoDeNota lancamento = LancamentoDeNota.Registrar(
            Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), AreaDoEnem.Redacao, 999.1234m, SituacaoDaProvaNoEnem.Presente);

        lancamento.Nota.Should().Be(999.1234m);
    }

    [Fact]
    public void Registrar_NotaComMaisDeQuatroCasas_Recusa()
    {
        Action registrar = () => LancamentoDeNota.Registrar(
            Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), AreaDoEnem.Redacao, 999.12345m, SituacaoDaProvaNoEnem.Presente);

        registrar.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Registrar_LancamentoImportado_GuardaOrigemComOsMesmosDados()
    {
        Guid lote = Guid.CreateVersion7();
        Guid inscricao = Guid.CreateVersion7();
        Guid etapa = Guid.CreateVersion7();
        LancamentoDeNota lancamento = LancamentoDeNota.Registrar(lote, inscricao, etapa, AreaDoEnem.Redacao, 600m, SituacaoDaProvaNoEnem.Presente);

        lancamento.TipoDeOrigem.Should().Be(TipoDeOrigemDoLancamento.Importacao);
        lancamento.OrigemDeImportacao!.LancamentoId.Should().Be(lancamento.Id);
        lancamento.OrigemDeImportacao!.TipoDeOrigem.Should().Be(lancamento.TipoDeOrigem);
        lancamento.OrigemDeImportacao!.LoteId.Should().Be(lote);
        lancamento.OrigemDeImportacao!.InscricaoId.Should().Be(inscricao);
        lancamento.OrigemDeImportacao!.EtapaProcessoId.Should().Be(etapa);
        lancamento.OrigemDeImportacao!.ItemCodigo.Should().Be(lancamento.ItemCodigo);
    }

    [Fact(DisplayName = "conflito com menos de duas linhas é recusado")]
    public void OcorrenciaConflito_ComUmaLinha_Recusa()
    {
        Action registrar = () => OcorrenciaDoLoteDeNotas.Conflito(Guid.CreateVersion7(), new(Guid.CreateVersion7(), LotesDoEnemDeTeste.LinhasEmConflito(Areas(), 3)), []);

        registrar.Should().Throw<ArgumentException>();
    }

    [Fact(DisplayName = "o lote guarda a versão e as avaliações, cada uma na situação que o cruzamento deu à inscrição")]
    public void Registrar_ComAvaliacoes_GuardaAsDoCruzamento()
    {
        ResultadoDoCruzamento cruzamento = Cruzamento();
        Guid oferta = Guid.CreateVersion7();
        IReadOnlyList<AvaliacaoApurada> avaliacoes =
        [
            new(cruzamento.ComNota[0].InscricaoId, oferta, "TECNOLOGICA", SituacaoDaAvaliacao.Apurada, new MediaPonderada(674.5m, 1m)),
        ];

        LoteDeNotasDoEnem lote = Registrar(cruzamento, avaliacoes: avaliacoes);

        lote.VersaoConfiguracaoId.Should().NotBeEmpty();
        lote.Avaliacoes.Should().HaveCount(1).And.OnlyContain(a => a.LoteId == lote.Id && a.EtapaProcessoId == lote.EtapaProcessoId);
    }

    [Fact(DisplayName = "avaliação de inscrição fora do cruzamento, ou com situação que o cruzamento não deu, é recusada")]
    public void Registrar_AvaliacaoIncoerenteComOCruzamento_Recusa()
    {
        ResultadoDoCruzamento cruzamento = Cruzamento();
        Guid oferta = Guid.CreateVersion7();
        AvaliacaoApurada deQuemNaoEDoCruzamento = new(Guid.CreateVersion7(), oferta, "TECNOLOGICA", SituacaoDaAvaliacao.InscritoSemLinha, null);
        AvaliacaoApurada comSituacaoErrada = new(cruzamento.Conflitos[0].InscricaoId, oferta, "TECNOLOGICA", SituacaoDaAvaliacao.Apurada, new MediaPonderada(600m, 1m));

        Action fora = () => Registrar(cruzamento, avaliacoes: [deQuemNaoEDoCruzamento]);
        Action errada = () => Registrar(cruzamento, avaliacoes: [comSituacaoErrada]);

        fora.Should().Throw<ArgumentException>();
        errada.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Registrar_MediaApurada_GuardaAsSomasEANota()
    {
        AvaliacaoApurada apurada = new(Guid.CreateVersion7(), Guid.CreateVersion7(), "TECNOLOGICA", SituacaoDaAvaliacao.Apurada, new MediaPonderada(13807m, 23m));

        AvaliacaoDaEtapa avaliacao = AvaliacaoDaEtapa.Registrar(Guid.CreateVersion7(), Guid.CreateVersion7(), apurada);

        avaliacao.SomaPonderada.Should().Be(13807m);
        avaliacao.SomaDosPesos.Should().Be(23m);
        avaliacao.Nota.Should().Be(13807m / 23m);
    }

    [Theory(DisplayName = "só a avaliação apurada tem nota, e a nota fica entre 0 e 1000")]
    [InlineData(SituacaoDaAvaliacao.Apurada, null)]
    [InlineData(SituacaoDaAvaliacao.EmConflito, 0.0)]
    [InlineData(SituacaoDaAvaliacao.Apurada, 1000.1)]
    public void AvaliacaoDaEtapa_NotaIncoerenteComASituacao_Recusa(SituacaoDaAvaliacao situacao, double? nota)
    {
        AvaliacaoApurada apurada = new(Guid.CreateVersion7(), Guid.CreateVersion7(), "TECNOLOGICA", situacao, nota.HasValue ? new MediaPonderada((decimal)nota.Value, 1m) : null);

        Action registrar = () => AvaliacaoDaEtapa.Registrar(Guid.CreateVersion7(), Guid.CreateVersion7(), apurada);

        registrar.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Registrar_LinhasEmConflito_GuardaAvaliacoesPorCurso()
    {
        ResultadoDoCruzamento cruzamento = Cruzamento();
        Guid inscricao = cruzamento.Conflitos[0].InscricaoId;
        Guid[] cursos = [Guid.CreateVersion7(), Guid.CreateVersion7()];
        AvaliacaoDaLinhaEmConflito[] linhas = [.. new[] { 3, 4 }.SelectMany(numero => cursos.Select((curso, indice) =>
            new AvaliacaoDaLinhaEmConflito(inscricao, numero, curso, "TECNOLOGICA", new(numero * 100m + indice, 1m))))];
        AvaliacaoApurada[] gerais = [.. cursos.Select(curso => new AvaliacaoApurada(
            inscricao, curso, "TECNOLOGICA", SituacaoDaAvaliacao.EmConflito, null))];

        LoteDeNotasDoEnem lote = RegistrarComApuracao(cruzamento, new(gerais, linhas));

        lote.Avaliacoes.Should().HaveCount(2).And.OnlyContain(a => a.Situacao == SituacaoDaAvaliacao.EmConflito && a.Nota == null);
        lote.Avaliacoes.Select(a => a.OfertaCursoId).Should().BeEquivalentTo(cursos);
        ConferirLinhasDoConflito(lote, linhas);
    }

    private static void ConferirLinhasDoConflito(LoteDeNotasDoEnem lote, AvaliacaoDaLinhaEmConflito[] esperadas)
    {
        LinhaDoConflitoDoRetorno[] gravadas = [.. lote.Ocorrencias.SelectMany(o => o.LinhasDoConflito)];
        gravadas.Select(linha => linha.NumeroDaLinha).Should().BeEquivalentTo([3, 4]);
        System.Text.Json.JsonSerializer.Serialize(gravadas).Should().NotContain("Cpf").And.NotContain("Nome").And.NotContain("Sexo");
        foreach (LinhaDoConflitoDoRetorno linha in gravadas)
        {
            linha.Avaliacoes.Should().HaveCount(2);
            foreach (AvaliacaoDaLinhaEmConflito esperada in esperadas.Where(a => a.NumeroDaLinha == linha.NumeroDaLinha))
            {
                AvaliacaoDoConflito gravada = linha.Avaliacoes.Single(a => a.OfertaCursoId == esperada.OfertaCursoId);
                gravada.SomaPonderada.Should().Be(esperada.Media.SomaPonderada);
                gravada.SomaDosPesos.Should().Be(esperada.Media.SomaDosPesos);
            }
        }
    }

    [Fact]
    public void Registrar_AvaliacaoDeLinhaForaDoConflito_Recusa()
    {
        ResultadoDoCruzamento cruzamento = Cruzamento();
        AvaliacaoDaLinhaEmConflito avaliacao = new(cruzamento.Conflitos[0].InscricaoId, 9, Guid.CreateVersion7(), "TECNOLOGICA", new(600m, 1m));
        Action registrar = () => RegistrarComApuracao(cruzamento, new([], [avaliacao]));
        registrar.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Registrar_AvaliacaoRepetidaNaLinhaECurso_Recusa()
    {
        ResultadoDoCruzamento cruzamento = Cruzamento();
        AvaliacaoDaLinhaEmConflito avaliacao = new(cruzamento.Conflitos[0].InscricaoId, 3, Guid.CreateVersion7(), "TECNOLOGICA", new(600m, 1m));
        Action registrar = () => RegistrarComApuracao(cruzamento, new([], [avaliacao, avaliacao]));
        registrar.Should().Throw<ArgumentException>();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Registrar_CursosDasLinhasDiferentesDosCursosDaInscricao_Recusa(bool faltaCurso)
    {
        ResultadoDoCruzamento cruzamento = Cruzamento();
        Guid inscricao = cruzamento.Conflitos[0].InscricaoId;
        Guid primeiroCurso = Guid.CreateVersion7();
        Guid segundoCurso = Guid.CreateVersion7();
        Guid[] cursosDaInscricao = faltaCurso ? [primeiroCurso, segundoCurso] : [primeiroCurso];
        Guid[] cursosDasLinhas = faltaCurso ? [primeiroCurso] : [primeiroCurso, segundoCurso];
        AvaliacaoApurada[] gerais = [.. cursosDaInscricao.Select(curso => new AvaliacaoApurada(inscricao, curso, "TECNOLOGICA", SituacaoDaAvaliacao.EmConflito, null))];
        AvaliacaoDaLinhaEmConflito[] linhas = [.. new[] { 3, 4 }.SelectMany(numero => cursosDasLinhas.Select(curso => new AvaliacaoDaLinhaEmConflito(inscricao, numero, curso, "TECNOLOGICA", new(600m, 1m))))];
        Action registrar = () => RegistrarComApuracao(cruzamento, new(gerais, linhas));
        registrar.Should().Throw<ArgumentException>().WithMessage("As avaliações das linhas do conflito devem cobrir os mesmos cursos da inscrição.*");
    }

    [Fact]
    public void Registrar_InscricaoEmConflitoSemCurso_AceitaLinhasSemAvaliacoes()
    {
        LoteDeNotasDoEnem lote = RegistrarComApuracao(Cruzamento(), new([], []));
        lote.Ocorrencias.SelectMany(ocorrencia => ocorrencia.LinhasDoConflito).Should().HaveCount(2).And.OnlyContain(linha => linha.Avaliacoes.Count == 0);
    }

    [Fact]
    public void Registrar_SemConflito_NaoGuardaLinhas()
    {
        LoteDeNotasDoEnem lote = RegistrarComApuracao(new([], [], []), new([], []));
        lote.Ocorrencias.SelectMany(o => o.LinhasDoConflito).Should().BeEmpty();
    }

    private static LoteDeNotasDoEnem RegistrarComApuracao(ResultadoDoCruzamento cruzamento, ApuracaoDoLote apuracao) =>
        LoteDeNotasDoEnem.Registrar(
            new(Guid.CreateVersion7(), Guid.CreateVersion7(), "2025"), new("INEP_ENEM_RETORNO", "v1", Hash, Hash),
            new("conta-admin", null, DateTimeOffset.UtcNow), 20, Guid.CreateVersion7(), cruzamento, apuracao);

}
