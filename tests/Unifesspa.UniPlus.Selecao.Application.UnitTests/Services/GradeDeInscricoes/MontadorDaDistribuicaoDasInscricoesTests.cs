namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.GradeDeInscricoes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.OfertasDeCurso;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services.GradeDeInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

public sealed class MontadorDaDistribuicaoDasInscricoesTests
{
    private static readonly Guid OfertaId = Guid.Parse("00000000-0000-0000-0000-000000000001");
    private static readonly DateTimeOffset Instante = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Montar_GradeSemOfertasComInscricoesEnviadas_RetornaOfertasVazias()
    {
        DistribuicoesDoProcessoDto resultado = Montar(new(1, []), new(3, []), []);

        resultado.Ofertas.Should().BeEmpty();
    }

    [Fact]
    public void Montar_DuasOpcoesEPreenchimento_ConservaDadosETotaisDistintos()
    {
        OfertaDaGrade oferta = Oferta(OfertaId, "Curso");
        ContagemDaOpcaoDaOferta primeira = Contagem(OfertaId, 1, 17, [new("AC", "Outro nome", 9), new("IND", "Outro", 12)]);
        ContagemDaOpcaoDaOferta segunda = Contagem(OfertaId, 2, 17, [new("AC", "Outro", 17)]);
        IdentificacaoAtualDaOferta identificacao = new(OfertaId, Guid.NewGuid(), "CURSO", new(Guid.NewGuid(), "CAM", "Campus atual"));
        DistribuicoesDoProcessoDto resultado = Montar(new(2, [oferta]), new(17, [primeira, segunda]), [identificacao]);
        OfertaDistribuidaDto item = resultado.Ofertas.Should().ContainSingle().Subject;
        item.Nome.Should().Be(new OfertaDeCursoCertameDto(OfertaId, "Curso", "Bacharelado", "Unidade", "Marabá", "REGULAR", ["MATUTINO"]).Nome);
        ConferirIdentificacao(item, identificacao);
        item.Opcoes.Select(opcao => opcao.CandidatosPorVaga).Should().Equal(2.12m, 2.12m);
        item.Opcoes[0].Modalidades.Select(modalidade => modalidade.Inscricoes).Should().Equal(9, 12);
        resultado.ConsultadoEm.Should().Be(Instante);
        resultado.Links.Should().BeNull();
    }

    private static void ConferirIdentificacao(OfertaDistribuidaDto item, IdentificacaoAtualDaOferta identificacao)
    {
        item.Codigo.Should().Be("OFERTA");
        item.Curso.Should().Be(new CursoDaOfertaDto(identificacao.CursoId, "CURSO", "Curso", "Bacharelado"));
        item.Campus.Should().Be(new CampusDaOfertaDto(identificacao.Campus!.Id, "CAM", "Campus atual", "Marabá"));
        item.Turnos.Should().Equal(new TurnoDaOfertaDto("MATUTINO", "Matutino"));
    }

    [Fact]
    public void Montar_VagasDaOfertaDiferentesDaSomaDasModalidades_PreservaCampoDaOferta()
    {
        OfertaDaGrade oferta = Oferta(OfertaId, "Curso") with { TotalDeVagas = 10 };
        OfertaDistribuidaDto resultado = Montar(new(1, [oferta]), new(0, []), []).Ofertas[0];

        resultado.Vagas.Should().Be(10);
        resultado.Opcoes[0].Modalidades.Sum(modalidade => modalidade.Vagas).Should().Be(8);
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 2)]
    [InlineData(null, 0)]
    public void Montar_SemContagens_PreservaOpcoesEValoresZerados(int? numero, int quantidade)
    {
        OfertaDistribuidaDto oferta = Montar(new(numero, [Oferta(OfertaId, "Curso")]), new(0, []), []).Ofertas[0];
        oferta.Opcoes.Should().HaveCount(quantidade);
        oferta.Curso.Should().BeNull();
        oferta.Campus.Should().BeNull();
        foreach (OpcaoDistribuidaDto opcao in oferta.Opcoes)
        {
            opcao.TotalDeInscricoes.Should().Be(0);
            opcao.CandidatosPorVaga.Should().Be(0m);
            opcao.Modalidades.Select(item => item.Inscricoes).Should().Equal(0, 0);
            opcao.Modalidades[1].CandidatosPorVaga.Should().BeNull();
        }
    }

    [Fact]
    public void Montar_CampusAusente_PreservaCurso()
    {
        IdentificacaoAtualDaOferta identificacao = new(OfertaId, Guid.NewGuid(), "CURSO", null);
        OfertaDistribuidaDto oferta = Montar(new(1, [Oferta(OfertaId, "Curso")]), new(0, []), [identificacao]).Ofertas[0];
        oferta.Curso.Should().NotBeNull();
        oferta.Campus.Should().BeNull();
    }

    [Fact]
    public void Montar_NomesComAcentoEIguais_OrdenaPelaCulturaEPeloIdentificador()
    {
        Guid anterior = Guid.Parse("00000000-0000-0000-0000-000000000002");
        Guid posterior = Guid.Parse("00000000-0000-0000-0000-000000000003");
        GradeDeInscricoesDoProcesso grade = new(1, [Oferta(OfertaId, "Zoologia"), Oferta(posterior, "Ênfase"), Oferta(anterior, "ênfase")]);
        Montar(grade, new(0, []), []).Ofertas.Select(item => item.OfertaCursoId).Should().Equal(anterior, posterior, OfertaId);
    }

    [Theory]
    [InlineData(17, 8, 2.12)]
    [InlineData(0, 8, 0)]
    public void De_VagasPositivas_ArredondaParaPar(long inscricoes, int vagas, double esperado) =>
        CandidatosPorVaga.De(inscricoes, vagas).Should().Be((decimal)esperado);

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void De_VagasNaoPositivas_RetornaNulo(int vagas) => CandidatosPorVaga.De(17, vagas).Should().BeNull();

    private static OfertaDaGrade Oferta(Guid id, string nome) => new(id,
        CopiaDaOfertaDeCurso.Criar("OFERTA", nome, "Bacharelado", "Unidade", "Marabá", "REGULAR", ["MATUTINO"]).Value!,
        8, [new("AC", "Ampla", 8), new("IND", "Indígena", 0)]);

    private static ContagemDaOpcaoDaOferta Contagem(Guid id, int ordem, long total, IReadOnlyList<ContagemDaModalidade> modalidades) =>
        new(id, ordem, total, 3, modalidades);

    private static DistribuicoesDoProcessoDto Montar(GradeDeInscricoesDoProcesso grade, ContagensDasDistribuicoes contagens,
        IReadOnlyList<IdentificacaoAtualDaOferta> identificacoes) =>
        MontadorDaDistribuicaoDasInscricoes.Montar(grade, contagens, identificacoes, OfertaId, Instante);
}
