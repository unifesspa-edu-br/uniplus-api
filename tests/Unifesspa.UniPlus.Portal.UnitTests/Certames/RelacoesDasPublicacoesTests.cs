namespace Unifesspa.UniPlus.Portal.UnitTests.Certames;

using AwesomeAssertions;

using Unifesspa.UniPlus.Portal.Application.Certames;
using Unifesspa.UniPlus.Portal.Application.Certames.Origens;

public sealed class RelacoesDasPublicacoesTests
{
    private static readonly Guid Original = Guid.Parse("0192a000-0000-7000-8000-000000000001");
    private static readonly Guid Posterior = Guid.Parse("0192a000-0000-7000-8000-000000000002");
    private static readonly Uri Endereco = new("https://acervo.example/ato.pdf");

    [Theory(DisplayName = "Correção informa natureza, título e documento principal")]
    [InlineData(NaturezaDaCorrecaoDoEvento.Errata)]
    [InlineData(NaturezaDaCorrecaoDoEvento.Retificacao)]
    public async Task Compor_CorrecaoPublicada_InformaDados(NaturezaDaCorrecaoDoEvento natureza)
    {
        RelacoesDoAto relacoes = new(new CorrecaoDaOrigem(Posterior, "Correção", " 12 ", natureza), null);
        EventoDaLinhaDoTempo evento = await Compor(relacoes, true);

        evento.CorrigidaPor.Should().Be(new CorrecaoDoEvento(Posterior, "Correção nº 12", natureza, Endereco));
        evento.SubstituidaPor.Should().BeNull();
        evento.Titulo.Should().Be("Edital nº 1");
        evento.Descricao.Should().Be("Motivo");
    }

    [Fact(DisplayName = "Correção aguarda o documento no acervo")]
    public async Task Compor_CorrecaoSemDocumento_EnderecoNulo()
    {
        EventoDaLinhaDoTempo evento = await Compor(new(new(Posterior, "Errata", " ", NaturezaDaCorrecaoDoEvento.Errata), null), false);

        evento.CorrigidaPor!.Titulo.Should().Be("Errata");
        evento.CorrigidaPor.DocumentoUrl.Should().BeNull();
    }

    [Fact(DisplayName = "Substituição informa data, título e documento")]
    public async Task Compor_SubstituicaoPublicada_InformaDados()
    {
        DateOnly data = new(2026, 12, 6);
        EventoDaLinhaDoTempo evento = await Compor(new(null, new(Posterior, "Resultado", " 2 ", data)), true);

        evento.SubstituidaPor.Should().Be(new SubstituicaoDoEvento(Posterior, "Resultado nº 2", data, Endereco));
        evento.CorrigidaPor.Should().BeNull();
    }

    [Fact(DisplayName = "Publicação sem correção ou substituição mantém ambos os campos nulos")]
    public async Task Compor_SemRelacoes_CamposNulos()
    {
        EventoDaLinhaDoTempo evento = await Compor(new(null, null), false);

        evento.CorrigidaPor.Should().BeNull();
        evento.SubstituidaPor.Should().BeNull();
    }

    private static async Task<EventoDaLinhaDoTempo> Compor(RelacoesDoAto relacoes, bool comDocumento)
    {
        Dictionary<Guid, IReadOnlyList<DocumentoDoEvento>> documentos = [];
        if (comDocumento)
        {
            documentos[Posterior] = [new(PapelDoDocumento.Principal, "ato.pdf", "application/pdf", 10, Endereco)];
        }

        CertameDaOrigem certame = new(Original, Original, "Certame", null, null, documentos, SituacaoDaInscricao.EmBreve)
        {
            RelacoesPorAto = new Dictionary<Guid, RelacoesDoAto> { [Original] = relacoes },
        };
        AtoDaOrigem ato = new(Original, "EDITAL", "Edital", 2026, "1", new DateOnly(2026, 1, 2), true, "Motivo");
        return (await new ComposicaoDaPaginaDoCertame(new ContratoFalso(certame), new RegistroFalso(ato))
            .ComporPorIdentificadorAsync("certame", CancellationToken.None)).Value!.LinhaDoTempo.Single();
    }

    private sealed class ContratoFalso(CertameDaOrigem certame) : IContratoPublicoDoCertame
    {
        public Task<ConsultaDoCertame> ObterPorIdentificadorAsync(string identificador, CancellationToken cancellationToken) =>
            Task.FromResult<ConsultaDoCertame>(new ConsultaDoCertame.Encontrado(certame));
    }

    private sealed class RegistroFalso(AtoDaOrigem ato) : IRegistroDeAtosDoCertame
    {
        public Task<LeituraDosAtos> LerAtosAsync(Guid processoSeletivoId, CancellationToken cancellationToken) =>
            Task.FromResult(new LeituraDosAtos([ato], null));
    }
}
