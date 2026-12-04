namespace Unifesspa.UniPlus.Portal.UnitTests.DivulgacaoProvisoria;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.DivulgacaoProvisoria;
using Unifesspa.UniPlus.Portal.Application.Certames;
using Unifesspa.UniPlus.Portal.Application.Certames.Origens;
using Unifesspa.UniPlus.Portal.Infrastructure.Origens;

public sealed class RegistroDeAtosComEditalProvisorioTests
{
    [Fact]
    public async Task LerAtosAsync_ComProcessoProvisorio_DevolveEditalSemConsultarOrigem()
    {
        RegistroFalso origem = new();
        RegistroDeAtosComEditalProvisorio registro = new(origem);
        foreach (ProcessoDivulgadoProvisoriamente processo in ProcessosDivulgadosProvisoriamente.Todos)
        {
            LeituraDosAtos leitura = await registro.LerAtosAsync(processo.ProcessoSeletivoId, CancellationToken.None);
            leitura.Falha.Should().BeNull();
            leitura.Atos.Should().ContainSingle().Which.Id.Should().Be(processo.AtoDoEditalId);
        }

        origem.Chamadas.Should().Be(0);
    }

    [Fact]
    public async Task LerAtosAsync_ComOutroProcesso_RepassaAOrigem()
    {
        RegistroFalso origem = new();
        RegistroDeAtosComEditalProvisorio registro = new(origem);
        LeituraDosAtos leitura = await registro.LerAtosAsync(Guid.Empty, CancellationToken.None);
        leitura.Should().BeSameAs(origem.Leitura);
        origem.Chamadas.Should().Be(1);
    }

    [Fact]
    public async Task ComporPorIdentificadorAsync_ComEditalProvisorio_MontaEventoComDocumento()
    {
        ProcessoDivulgadoProvisoriamente processo = ProcessosDivulgadosProvisoriamente.Todos[0];
        Uri endereco = new("https://acervo.example/edital.pdf");
        DocumentoDoEvento documento = new(PapelDoDocumento.Principal, processo.NomeDoArquivoDoEdital, "application/pdf", 0, endereco);
        Dictionary<Guid, IReadOnlyList<DocumentoDoEvento>> documentos = new() { [processo.AtoDoEditalId] = [documento] };
        CertameDaOrigem certame = new(processo.ProcessoSeletivoId, processo.AtoDoEditalId, processo.Nome,
            processo.NumeroDoEdital, endereco, documentos, SituacaoDaInscricao.EmBreve);
        ComposicaoDaPaginaDoCertame composicao = new(new ContratoFalso(certame), new RegistroDeAtosComEditalProvisorio(new RegistroFalso()));
        PaginaDoCertame pagina = (await composicao.ComporPorIdentificadorAsync(processo.IdentificadorLegivel, CancellationToken.None)).Value!;
        pagina.Degradacao.Should().BeNull();
        pagina.DataDoAto.Should().Be(new DateOnly(2026, 12, 4));
        pagina.LinhaDoTempo.Should().ContainSingle().Which.Titulo.Should().Be("Edital nº 50/2026");
        pagina.LinhaDoTempo[0].DocumentoUrl.Should().Be(pagina.DocumentoEditalUrl);
    }

    private sealed class RegistroFalso : IRegistroDeAtosDoCertame
    {
        public int Chamadas { get; private set; }
        public LeituraDosAtos Leitura { get; } = new([], null);

        public Task<LeituraDosAtos> LerAtosAsync(Guid processoSeletivoId, CancellationToken cancellationToken)
        {
            Chamadas++;
            return Task.FromResult(Leitura);
        }
    }

    private sealed class ContratoFalso(CertameDaOrigem certame) : IContratoPublicoDoCertame
    {
        public Task<ConsultaDoCertame> ObterPorIdentificadorAsync(string identificador, CancellationToken cancellationToken) =>
            Task.FromResult<ConsultaDoCertame>(new ConsultaDoCertame.Encontrado(certame));
    }
}
