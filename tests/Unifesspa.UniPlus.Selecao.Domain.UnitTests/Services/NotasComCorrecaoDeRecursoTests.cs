namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using NotasAplicadas = (
    System.Collections.Generic.IReadOnlyList<Unifesspa.UniPlus.Selecao.Domain.Interfaces.AvaliacaoVigente> Avaliacoes,
    System.Collections.Generic.IReadOnlyList<Unifesspa.UniPlus.Selecao.Domain.ValueObjects.EvidenciasDaInscricaoDoInep> Evidencias);

/// <summary>A primeira opção pondera as cinco áreas por igual, e a segunda conta Matemática em dobro.</summary>
public sealed class NotasComCorrecaoDeRecursoTests
{
    private const string PesosIguais = "PESOS_IGUAIS";
    private const string MatematicaEmDobro = "MATEMATICA_EM_DOBRO";

    private static readonly Guid Inscricao = Guid.CreateVersion7();
    private static readonly Guid Primeira = Guid.CreateVersion7();
    private static readonly Guid Segunda = Guid.CreateVersion7();
    private static readonly EdicaoDoEnemDaNota Edicao = EdicaoDoEnemDaNota.De("2025");
    private static readonly ILookup<Guid, Guid> Ofertas = new[] { Primeira, Segunda }.ToLookup(static _ => Inscricao);
    private static readonly EditalParaApuracaoDaNota Edital = new(
        new Dictionary<Guid, string> { [Primeira] = PesosIguais, [Segunda] = MatematicaEmDobro },
        new Dictionary<string, IReadOnlyList<PesoDaArea>> { [PesosIguais] = Pesos(1), [MatematicaEmDobro] = Pesos(2) });

    private static readonly EvidenciasDaInscricaoDoInep[] ComResultado = Evidencia(EvidenciaDoRetornoDoInep.ComResultado(2025));
    private static readonly EvidenciasDaInscricaoDoInep[] SemResultado = Evidencia(EvidenciaDoRetornoDoInep.SemResultado(2025));

    public static TheoryData<EvidenciaDoRetornoDoInep> FormasQueNaoRecebemCorrecao =>
    [
        EvidenciaDoRetornoDoInep.EdicaoNaoIndicada(2025),
        EvidenciaDoRetornoDoInep.InscricoesAindaAbertas(2025),
        EvidenciaDoRetornoDoInep.InscricaoForaDoUltimoEnvio(2025),
        EvidenciaDoRetornoDoInep.ConsultaIncompleta(2025, 1, 2),
        EvidenciaDoRetornoDoInep.ConsultaAindaNaoGerada(2025),
        EvidenciaDoRetornoDoInep.ConflitoPendente(2025),
    ];

    [Fact]
    public void Aplicar_SemCorrecao_DevolveAsListasRecebidas()
    {
        AvaliacaoVigente[] lidas = [Lida(Primeira, Areas(500))];

        NotasAplicadas resultado = Aplicar(lidas, ComResultado);

        resultado.Avaliacoes.Should().BeSameAs(lidas);
        resultado.Evidencias.Should().BeSameAs(ComResultado);
    }

    [Fact]
    public void Aplicar_UmaAreaMaior_SobeSoElaERecalculaAsDuasSomas()
    {
        AvaliacaoVigente[] lidas = [Lida(Primeira, Areas(500))];

        AvaliacaoVigente corrigida = Aplicar(lidas, ComResultado, Corrigida(AreaDoEnem.Matematica, 600))
            .Avaliacoes.Should().ContainSingle().Subject;

        corrigida.Areas.Select(static area => area.Nota).Should().Equal(500, 500, 500, 500, 600);
        (corrigida.Media!.SomaPonderada, corrigida.Media.SomaDosPesos).Should().Be((2600m, 5m));
        lidas[0].Areas.Should().OnlyContain(static area => area.Nota == 500);
    }

    [Theory(DisplayName = "O resultado preliminar é preservado quando o recurso não melhora a nota (UNI-REQ-0385)")]
    [InlineData(499)]
    [InlineData(500)]
    public void Aplicar_CorrecaoMenorOuIgual_DevolveAAvaliacaoComoFoiLida(int nota)
    {
        AvaliacaoVigente lida = Lida(Primeira, Areas(500), MatematicaEmDobro);

        Aplicar([lida], ComResultado, Corrigida(AreaDoEnem.Matematica, nota))
            .Avaliacoes.Should().ContainSingle().Which.Should().BeSameAs(lida);
    }

    [Fact(DisplayName = "Com os mesmos pesos, desiguais entre as áreas, a média corrigida nunca fica abaixo da lida")]
    public void Aplicar_MesmosPesosDesiguais_AMediaNuncaDiminui()
    {
        PesoDaArea[] pesos = [.. AreaDoEnem.Todas.Select(static (area, posicao) => new PesoDaArea(area, posicao + 1))];
        AreaDaAvaliacao[] areas = [.. AreaDoEnem.Todas.Select(
            static (area, posicao) => new AreaDaAvaliacao(area, 400 + (posicao * 50), SituacaoDaProvaNoEnem.Presente))];
        EditalParaApuracaoDaNota edital = new(
            Edital.GrupoPorOferta, Edital.Quadro.Keys.ToDictionary(static grupo => grupo, _ => (IReadOnlyList<PesoDaArea>)pesos));
        AvaliacaoVigente lida = Lida(Primeira, areas) with
        {
            Media = ApuracaoDaNotaDoEnem.Apurar([.. areas.Select(static a => new ResultadoDaAreaNoRetorno(a.AreaCodigo, a.Nota, a.Situacao))], pesos),
        };

        decimal[] medias = [.. CorrecoesAbaixoIguaisEAcima(areas).Select(corrigidas => NotasComCorrecaoDeRecurso
            .Aplicar([lida], ComResultado, corrigidas, Ofertas, edital).Avaliacoes.Single(static a => a.OfertaCursoId == Primeira).Media!.Valor)];

        medias.Should().HaveCount(243).And.OnlyContain(media => media >= lida.Media!.Valor).And.Contain(media => media > lida.Media!.Valor);
    }

    [Theory]
    [InlineData(SituacaoDaProvaNoEnem.Ausente, SituacaoDaProvaNoEnem.Presente, SituacaoDaProvaNoEnem.Presente)]
    [InlineData(SituacaoDaProvaNoEnem.Presente, SituacaoDaProvaNoEnem.Ausente, SituacaoDaProvaNoEnem.Presente)]
    public void Aplicar_MesmaNotaZero_ValeAProvaFeita(
        SituacaoDaProvaNoEnem lidaDoInep, SituacaoDaProvaNoEnem corrigida, SituacaoDaProvaNoEnem esperada)
    {
        AreaDaAvaliacao[] areas = [.. Areas(500).Take(4), new(AreaDoEnem.Matematica, 0, lidaDoInep)];

        AvaliacaoVigente resultado = Aplicar([Lida(Primeira, areas)], ComResultado, Corrigida(AreaDoEnem.Matematica, 0, corrigida))
            .Avaliacoes.Should().ContainSingle().Subject;

        resultado.Areas[4].Situacao.Should().Be(esperada);
    }

    [Fact]
    public void Aplicar_DuasOfertasDeGruposDiferentes_PonderaCadaUmaPeloProprioGrupo()
    {
        AvaliacaoVigente[] lidas = [Lida(Primeira, Areas(500)), Lida(Segunda, Areas(500), MatematicaEmDobro)];

        NotasAplicadas resultado = Aplicar(lidas, ComResultado, Corrigida(AreaDoEnem.Matematica, 600));

        resultado.Avaliacoes.Select(static a => (a.OfertaCursoId, a.GrupoAreaEnemCodigo, a.Media!.SomaPonderada, a.Media.SomaDosPesos))
            .Should().BeEquivalentTo([(Primeira, PesosIguais, 2600m, 5m), (Segunda, MatematicaEmDobro, 3200m, 6m)]);
    }

    [Fact]
    public void Aplicar_OfertasComAreasLidasDiferentes_CorrigeCadaUmaPelasProprias()
    {
        AvaliacaoVigente semMelhora = Lida(Segunda, Areas(700), MatematicaEmDobro);

        NotasAplicadas resultado = Aplicar([Lida(Primeira, Areas(500)), semMelhora], ComResultado, Corrigida(AreaDoEnem.Matematica, 600));

        resultado.Avaliacoes.Single(static a => a.OfertaCursoId == Primeira).Areas[4].Nota.Should().Be(600);
        resultado.Avaliacoes.Single(static a => a.OfertaCursoId == Segunda).Should().BeSameAs(semMelhora);
    }

    [Fact]
    public void Aplicar_SemResultadoNoInepComAsCincoAreas_PassaATerResultadoEmCadaOferta()
    {
        NotasAplicadas resultado = Aplicar([], SemResultado, CincoCorrigidas(600));

        resultado.Avaliacoes.Select(static a => (a.OfertaCursoId, a.Situacao, a.Media!.Valor)).Should().BeEquivalentTo(
            [(Primeira, SituacaoDaAvaliacao.Apurada, 600m), (Segunda, SituacaoDaAvaliacao.Apurada, 600m)]);
        resultado.Evidencias.Should().ContainSingle().Which.Evidencias.Should().Equal(EvidenciaDoRetornoDoInep.ComResultado(2025));
        SemResultado[0].Evidencias.Should().Equal(EvidenciaDoRetornoDoInep.SemResultado(2025));
    }

    [Fact]
    public void Aplicar_SemResultadoNoInepComQuatroAreas_NadaMuda()
    {
        AvaliacaoVigente lida = Lida(Primeira, Areas(500));

        NotasAplicadas resultado = Aplicar([lida], SemResultado, [.. CincoCorrigidas(600).Take(4)]);

        resultado.Avaliacoes.Should().ContainSingle().Which.Should().BeSameAs(lida);
        resultado.Evidencias.Should().Equal(SemResultado);
    }

    [Fact]
    public void Aplicar_SemResultadoNoInep_DescartaAAvaliacaoAnteriorMesmoMaior()
    {
        NotasAplicadas resultado = Aplicar([Lida(Primeira, Areas(900))], SemResultado, CincoCorrigidas(600));

        resultado.Avaliacoes.Should().HaveCount(2).And.OnlyContain(static a => a.Media!.Valor == 600);
    }

    [Theory]
    [InlineData(5, 2)]
    [InlineData(4, 1)]
    public void Aplicar_OfertaSemAvaliacao_SoACriaComAsCincoAreas(int areasCorrigidas, int avaliacoes)
    {
        NotasAplicadas resultado = Aplicar([Lida(Primeira, Areas(500))], ComResultado, [.. CincoCorrigidas(600).Take(areasCorrigidas)]);

        resultado.Avaliacoes.Should().HaveCount(avaliacoes);
        resultado.Evidencias.Should().Equal(ComResultado);
    }

    [Fact]
    public void Aplicar_AvaliacaoEmConflito_NaoMuda()
    {
        AvaliacaoVigente[] emConflito = [EmConflito(Primeira), EmConflito(Segunda)];

        Aplicar(emConflito, ComResultado, CincoCorrigidas(600)).Avaliacoes.Should().BeEquivalentTo(emConflito);
    }

    [Theory]
    [MemberData(nameof(FormasQueNaoRecebemCorrecao))]
    public void Aplicar_EvidenciaSemResultadoDefinido_NadaMuda(EvidenciaDoRetornoDoInep evidencia)
    {
        EvidenciasDaInscricaoDoInep[] evidencias = Evidencia(evidencia);

        NotasAplicadas resultado = Aplicar([], evidencias, CincoCorrigidas(600));

        resultado.Avaliacoes.Should().BeEmpty();
        resultado.Evidencias.Should().Equal(evidencias);
    }

    [Fact]
    public void Aplicar_DuasEdicoes_CorrigeSoADaCorrecao()
    {
        EdicaoDoEnemDaNota anterior = EdicaoDoEnemDaNota.De("2024");
        AvaliacaoVigente atual = Lida(Primeira, Areas(500));
        EvidenciasDaInscricaoDoInep[] evidencias = Evidencia(
            EvidenciaDoRetornoDoInep.ComResultado(2024), EvidenciaDoRetornoDoInep.ComResultado(2025));

        NotasAplicadas resultado = Aplicar([atual, Lida(Primeira, Areas(500), edicao: anterior)], evidencias,
            Corrigida(AreaDoEnem.Matematica, 600, edicao: anterior));

        resultado.Avaliacoes.Select(static a => (a.Edicao.Ano, a.Areas[4].Nota)).Should().Equal((2024, 600m), (2025, 500m));
        resultado.Avaliacoes[1].Should().BeSameAs(atual);
    }

    [Fact]
    public void Aplicar_InscricaoOuEdicaoSemEvidencia_IgnoraACorrecao()
    {
        AvaliacaoVigente[] lidas = [Lida(Primeira, Areas(500))];
        NotaCorrigidaPorRecurso[] semEvidencia =
        [
            .. CincoCorrigidas(900).Select(static nota => nota with { InscricaoId = Guid.CreateVersion7() }),
            .. CincoCorrigidas(900).Select(static nota => nota with { Edicao = EdicaoDoEnemDaNota.De("2023") }),
        ];

        Aplicar(lidas, ComResultado, semEvidencia).Avaliacoes.Should().ContainSingle().Which.Should().BeSameAs(lidas[0]);
    }

    [Fact]
    public void Aplicar_PesoDiferenteDoDaLeitura_RecalculaPeloEditalRecebido()
    {
        AvaliacaoVigente corrigida = Aplicar([Lida(Segunda, Areas(500), PesosIguais)], ComResultado, Corrigida(AreaDoEnem.Redacao, 600))
            .Avaliacoes.Should().ContainSingle().Subject;

        (corrigida.GrupoAreaEnemCodigo, corrigida.Media!.SomaPonderada, corrigida.Media.SomaDosPesos)
            .Should().Be((MatematicaEmDobro, 3100m, 6m));
    }

    [Fact]
    public void Aplicar_EntradaForaDeOrdem_DevolveOrdenadoSemAlterarARecebida()
    {
        AvaliacaoVigente[] lidas = [.. new[] { Primeira, Segunda }.OrderDescending()
            .Select(static oferta => Lida(oferta, [.. Areas(500).AsEnumerable().Reverse()]))];

        NotasAplicadas resultado = Aplicar(lidas, ComResultado, Corrigida(AreaDoEnem.Matematica, 600));

        resultado.Avaliacoes.Select(static a => a.OfertaCursoId).Should().BeInAscendingOrder();
        resultado.Avaliacoes.Should().AllSatisfy(static a => a.Areas.Select(static area => area.AreaCodigo).Should().Equal(AreaDoEnem.Todas));
        lidas.Select(static a => a.OfertaCursoId).Should().BeInDescendingOrder();
    }

    private static NotasAplicadas Aplicar(
        AvaliacaoVigente[] lidas, EvidenciasDaInscricaoDoInep[] evidencias, params NotaCorrigidaPorRecurso[] corrigidas) =>
        NotasComCorrecaoDeRecurso.Aplicar(lidas, evidencias, corrigidas, Ofertas, Edital);

    // Cada uma das cinco áreas vem 100 abaixo, igual ou 100 acima da lida, em todas as combinações.
    private static IEnumerable<NotaCorrigidaPorRecurso[]> CorrecoesAbaixoIguaisEAcima(AreaDaAvaliacao[] lidas) =>
        Enumerable.Range(0, 243).Select(combinacao => lidas.Select((area, posicao) => Corrigida(
            area.AreaCodigo, area.Nota + (((combinacao / (int)Math.Pow(3, posicao) % 3) - 1) * 100))).ToArray());

    private static PesoDaArea[] Pesos(decimal matematica) =>
        [.. AreaDoEnem.Todas.Select(area => new PesoDaArea(area, area == AreaDoEnem.Matematica ? matematica : 1))];

    private static AreaDaAvaliacao[] Areas(decimal nota) =>
        [.. AreaDoEnem.Todas.Select(area => new AreaDaAvaliacao(area, nota, SituacaoDaProvaNoEnem.Presente))];

    private static AvaliacaoVigente Lida(
        Guid oferta, AreaDaAvaliacao[] areas, string grupo = PesosIguais, EdicaoDoEnemDaNota? edicao = null) => new(
        Inscricao, oferta, grupo, edicao ?? Edicao, SituacaoDaAvaliacao.Apurada,
        new MediaPonderada(areas.Sum(static area => area.Nota), areas.Length), areas);

    private static AvaliacaoVigente EmConflito(Guid oferta) =>
        new(Inscricao, oferta, PesosIguais, Edicao, SituacaoDaAvaliacao.EmConflito, Media: null, []);

    private static NotaCorrigidaPorRecurso Corrigida(string area, decimal nota,
        SituacaoDaProvaNoEnem situacao = SituacaoDaProvaNoEnem.Presente, EdicaoDoEnemDaNota? edicao = null) =>
        new(Inscricao, edicao ?? Edicao, new(area, nota, situacao), Guid.CreateVersion7());

    private static NotaCorrigidaPorRecurso[] CincoCorrigidas(decimal nota) => [.. AreaDoEnem.Todas.Select(area => Corrigida(area, nota))];

    private static EvidenciasDaInscricaoDoInep[] Evidencia(params EvidenciaDoRetornoDoInep[] evidencias) => [new(Inscricao, evidencias)];
}
