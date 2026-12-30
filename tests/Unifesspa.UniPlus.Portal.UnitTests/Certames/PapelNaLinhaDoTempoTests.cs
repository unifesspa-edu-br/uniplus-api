namespace Unifesspa.UniPlus.Portal.UnitTests.Certames;

using AwesomeAssertions;

using Unifesspa.UniPlus.Portal.Application.Certames;
using Unifesspa.UniPlus.Portal.Application.Certames.Origens;

public sealed class PapelNaLinhaDoTempoTests
{
    [Fact]
    public async Task Compor_AtosComMesmoTitulo_UsaPapelPeloIdentificador()
    {
        Cenario cenario = new();
        PaginaDoCertame pagina = await cenario.ComporAsync();
        ConferirTitulos(pagina, cenario.Ids);
        ConferirPapeis(pagina, cenario.Ids);
    }

    [Fact]
    public async Task Compor_ResultadoAntigo_PreservaPapelDaOrigem()
    {
        Cenario cenario = new();
        PaginaDoCertame pagina = await cenario.ComporAsync();
        EventoDaLinhaDoTempo antigo = pagina.LinhaDoTempo.Single(evento => evento.Id == cenario.Ids[0]);
        antigo.Data.Should().Be(new DateOnly(2020, 1, 1));
        antigo.Papel.Should().Be(new PapelDaPublicacao("PRELIMINAR", "Preliminar"));
    }

    [Fact]
    public async Task Compor_SemListaDePapeis_ConservaTodosOsAtos()
    {
        Cenario cenario = new();
        PaginaDoCertame pagina = await cenario.ComporAsync(semPapeis: true);
        pagina.Degradacao.Should().BeNull();
        pagina.LinhaDoTempo.Select(evento => evento.Id).Should().Equal(cenario.Ids.Reverse());
        pagina.LinhaDoTempo.Should().OnlyContain(evento => evento.Papel == null);
    }

    private static void ConferirTitulos(PaginaDoCertame pagina, Guid[] ids)
    {
        pagina.LinhaDoTempo.Where(evento => evento.Id != ids[3]).Select(static evento => evento.Titulo).Should().OnlyContain(titulo => titulo == "Resultado nº 1");
        pagina.LinhaDoTempo.Single(evento => evento.Id == ids[3]).Titulo.Should().Be("Aviso nº 1");
        pagina.LinhaDoTempo.Single(evento => evento.Id == ids[0]).CorrigidaPor!.AtoId.Should().Be(ids[2]);
    }

    private static void ConferirPapeis(PaginaDoCertame pagina, Guid[] ids)
    {
        PapelDaPublicacao preliminar = new PapelDaPublicacao("PRELIMINAR", "Preliminar");
        PapelDaPublicacao definitivo = new PapelDaPublicacao("DEFINITIVO", "Definitivo");
        pagina.LinhaDoTempo.Single(evento => evento.Id == ids[0]).Papel.Should().Be(preliminar);
        pagina.LinhaDoTempo.Single(evento => evento.Id == ids[1]).Papel.Should().Be(definitivo);
        pagina.LinhaDoTempo.Single(evento => evento.Id == ids[2]).Papel.Should().Be(preliminar);
        pagina.LinhaDoTempo.Single(evento => evento.Id == ids[3]).Papel.Should().BeNull();
        pagina.LinhaDoTempo.Single(evento => evento.Id == ids[4]).Papel.Should().BeNull();
    }

    private sealed class Cenario
    {
        internal Guid[] Ids { get; } = [Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid()];

        internal async Task<PaginaDoCertame> ComporAsync(bool semPapeis = false)
        {
            CertameDaOrigem certame = CriarCertame();
            if (semPapeis)
            {
                certame = certame with { PapeisPorAto = new Dictionary<Guid, PapelDaPublicacao?>() };
            }
            AtoDaOrigem[] atos = [.. Ids.Select(CriarAto)];
            return (await new ComposicaoDaPaginaDoCertame(new ContratoFalso(certame), new RegistroFalso(atos))
                .ComporPorIdentificadorAsync("certame", CancellationToken.None)).Value!;
        }

        private CertameDaOrigem CriarCertame() => new(Ids[0], Ids[0], "Certame", null, null,
            new Dictionary<Guid, IReadOnlyList<DocumentoDoEvento>>(), SituacaoDaInscricao.EmBreve)
        {
            PapeisPorAto = new Dictionary<Guid, PapelDaPublicacao?>
            {
                [Ids[0]] = new PapelDaPublicacao("PRELIMINAR", "Preliminar"),
                [Ids[1]] = new PapelDaPublicacao("DEFINITIVO", "Definitivo"),
                [Ids[2]] = new PapelDaPublicacao("PRELIMINAR", "Preliminar"),
                [Ids[3]] = null,
            },
            RelacoesPorAto = new Dictionary<Guid, RelacoesDoAto> { [Ids[0]] = new(new(Ids[2], "Resultado", "1", NaturezaDaCorrecaoDoEvento.Errata), null) },
        };

        private static AtoDaOrigem CriarAto(Guid id, int posicao) => new(id, posicao == 3 ? "AVISO" : "RESULTADO",
            posicao == 3 ? "Aviso" : "Resultado", 2026, "1", new DateOnly(posicao == 0 ? 2020 : 2026, 1, 1), posicao == 0, null);
    }

    private sealed class ContratoFalso(CertameDaOrigem certame) : IContratoPublicoDoCertame
    {
        public Task<ConsultaDoCertame> ObterPorIdentificadorAsync(string identificador, CancellationToken cancellationToken) =>
            Task.FromResult<ConsultaDoCertame>(new ConsultaDoCertame.Encontrado(certame));
    }

    private sealed class RegistroFalso(IReadOnlyList<AtoDaOrigem> atos) : IRegistroDeAtosDoCertame
    {
        public Task<LeituraDosAtos> LerAtosAsync(Guid processoSeletivoId, CancellationToken cancellationToken) =>
            Task.FromResult(new LeituraDosAtos(atos, null));
    }
}
