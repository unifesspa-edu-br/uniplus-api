namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Kernel.Pagination;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport.CertameDivulgadoDeTeste;

/// <summary>
/// Leitura pública do certame, detalhe e vitrine, sobre a tabela de divulgações.
/// </summary>
/// <remarks>
/// A existência da linha É a publicidade, e é isso que estes testes exercitam: não há critério de
/// visibilidade a aplicar na leitura, porque quem não é público não tem linha.
/// </remarks>
public sealed class LeituraPublicaDoCertameTests
{
    [Fact(DisplayName = "Certame sem divulgação responde não encontrado")]
    public async Task Detalhe_SemDivulgacao_NaoEncontrado()
    {
        // Inexistente, rascunho, sem versão vigente e com ato não confirmado caem aqui pelo mesmo
        // caminho: nenhum deles tem linha, então não há como distingui-los.
        ICertameDivulgadoRepository repository = Substitute.For<ICertameDivulgadoRepository>();
        repository.ObterParaLeituraAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns((CertameDivulgado?)null);

        Result<CertamePublicadoDto> resultado = await ObterCertamePublicadoQueryHandler.Handle(
            new ObterCertamePublicadoQuery(Guid.CreateVersion7(), Agora), repository, CancellationToken.None);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be("ProcessoSeletivo.NaoEncontrado");
    }

    [Fact(DisplayName = "Identificador sem certame publicado responde não encontrado")]
    public async Task DetalhePorIdentificador_SemDivulgacao_NaoEncontrado()
    {
        const string identificador = "processo-2026";
        ICertameDivulgadoRepository repository = Substitute.For<ICertameDivulgadoRepository>();
        repository.ObterParaLeituraPorIdentificadorAsync(identificador, Arg.Any<CancellationToken>())
            .Returns((CertameDivulgado?)null);

        Result<CertamePublicadoDto> resultado = await ObterCertamePublicadoQueryHandler.Handle(
            new ObterCertamePublicadoPorIdentificadorQuery(identificador, Agora), repository, CancellationToken.None);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be("ProcessoSeletivo.NaoEncontrado");
        await repository.Received(1).ObterParaLeituraPorIdentificadorAsync(identificador, CancellationToken.None);
    }

    [Fact(DisplayName = "Certame divulgado devolve a projeção que foi materializada")]
    public async Task Detalhe_ComDivulgacao_DevolveAProjecao()
    {
        Guid processoId = Guid.CreateVersion7();
        CertamePublicadoDto esperado = Projecao(processoId);
        ICertameDivulgadoRepository repository = Substitute.For<ICertameDivulgadoRepository>();
        repository.ObterParaLeituraAsync(processoId, Arg.Any<CancellationToken>())
            .Returns(Divulgado(processoId, esperado));

        Result<CertamePublicadoDto> resultado = await ObterCertamePublicadoQueryHandler.Handle(
            new ObterCertamePublicadoQuery(processoId, Agora), repository, CancellationToken.None);

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        resultado.Value!.AtoCriadorId.Should().Be(esperado.AtoCriadorId);
        resultado.Value.Periodo.Numero.Should().Be("001/2026");
        resultado.Value.Nome.Should().Be("SISU 2026.1", "o título é congelado na divulgação, não lido do agregado vivo");
    }

    [Theory(DisplayName = "O detalhe traz a situação do período no instante da leitura, pela regra da vitrine")]
    [InlineData(5, 30, SituacaoDoCertame.EmBreve)]
    [InlineData(-1, 30, SituacaoDoCertame.InscricoesAbertas)]
    [InlineData(-1, 3, SituacaoDoCertame.UltimosDias)]
    [InlineData(-30, -1, SituacaoDoCertame.Encerradas)]
    public async Task Detalhe_TrazASituacaoDoInstante(int diasAteAbrir, int diasAteFechar, SituacaoDoCertame esperada)
    {
        Guid processoId = Guid.CreateVersion7();
        ICertameDivulgadoRepository repository = Substitute.For<ICertameDivulgadoRepository>();
        repository.ObterParaLeituraAsync(processoId, Arg.Any<CancellationToken>())
            .Returns(Divulgado(
                processoId, Projecao(processoId),
                inscricoesDe: Agora.AddDays(diasAteAbrir), inscricoesAte: Agora.AddDays(diasAteFechar)));

        Result<CertamePublicadoDto> resultado = await ObterCertamePublicadoQueryHandler.Handle(
            new ObterCertamePublicadoQuery(processoId, Agora), repository, CancellationToken.None);

        resultado.Value!.Situacao.Should().Be(CodigoComRotulo<SituacaoDoCertame>.De(esperada));
    }

    [Fact(DisplayName = "A situação não entra no documento divulgado: é calculada na leitura")]
    public void Situacao_NaoEntraNoDocumentoDivulgado()
    {
        CertamePublicadoDto lido = Projecao(Guid.CreateVersion7()) with { Situacao = CodigoComRotulo<SituacaoDoCertame>.De(SituacaoDoCertame.InscricoesAbertas) };

        string documento = JsonSerializer.Serialize(lido with { Situacao = null }, ProjecaoDoCertamePublicado.OpcoesDoDocumento);

        documento.Should().NotContain("situacao");
    }

    [Fact(DisplayName = "O selo do detalhe muda quando a situação muda, com o mesmo documento divulgado")]
    public void Selo_MudaComASituacao()
    {
        CertamePublicadoDto certame = Projecao(Guid.CreateVersion7());

        string aberto = SeloDoCertamePublicado.De(certame with { Situacao = CodigoComRotulo<SituacaoDoCertame>.De(SituacaoDoCertame.InscricoesAbertas) });
        string ultimosDias = SeloDoCertamePublicado.De(certame with { Situacao = CodigoComRotulo<SituacaoDoCertame>.De(SituacaoDoCertame.UltimosDias) });

        ultimosDias.Should().NotBe(aberto);
    }

    [Fact(DisplayName = "O detalhe traz o edital de cada versão divulgada, da mais antiga à mais recente")]
    public async Task Detalhe_TrazOsEditaisPorVersao()
    {
        Guid processoId = Guid.CreateVersion7();
        CertameDivulgado divulgado = Divulgado(processoId, Projecao(processoId));
        AtoDivulgado retificacao = new(Guid.CreateVersion7(), 2, "https://acervo.teste/retificacao.pdf");
        AtoDivulgado abertura = new(Guid.CreateVersion7(), 1, "https://acervo.teste/abertura.pdf");
        Registrar(divulgado, retificacao);
        Registrar(divulgado, abertura);
        Result<CertamePublicadoDto> resultado = await LerCertameDivulgado(processoId, divulgado);

        resultado.Value!.EditaisPublicados!.Select(static e => (e.AtoId, e.UrlDownload?.OriginalString)).Should().Equal(
            (abertura.AtoId, abertura.UrlDownload),
            (retificacao.AtoId, retificacao.UrlDownload));
    }

    [Fact(DisplayName = "O ato que não criou versão vem depois das versões, por ordem estável")]
    public async Task Detalhe_PoeOAtoSemVersaoDepoisDasVersoes()
    {
        Guid processoId = Guid.CreateVersion7();
        CertameDivulgado divulgado = Divulgado(processoId, Projecao(processoId));
        AtoDivulgado aviso = new(Guid.CreateVersion7(), null, "https://acervo.teste/aviso.pdf");
        AtoDivulgado abertura = new(Guid.CreateVersion7(), 1, "https://acervo.teste/abertura.pdf");
        Registrar(divulgado, aviso);
        Registrar(divulgado, abertura);
        Result<CertamePublicadoDto> resultado = await LerCertameDivulgado(processoId, divulgado);

        resultado.Value!.EditaisPublicados!.Select(static e => e.AtoId).Should().Equal(abertura.AtoId, aviso.AtoId);
    }

    [Fact(DisplayName = "O edital divulgado devolve o principal e os anexos, com o registro antigo sem documentos")]
    public async Task Detalhe_TrazOsDocumentosDeCadaEdital()
    {
        Guid processoId = Guid.CreateVersion7();
        CertameDivulgado divulgado = Divulgado(processoId, Projecao(processoId));
        AtoDivulgado antigo = new(Guid.CreateVersion7(), 1, "https://acervo.teste/abertura.pdf");
        AtoDivulgado comAnexos = EditalComAnexos();
        Registrar(divulgado, antigo);
        Registrar(divulgado, comAnexos);
        Result<CertamePublicadoDto> resultado = await LerCertameDivulgado(processoId, divulgado);

        ConferirDocumentosDosEditais(resultado.Value!.EditaisPublicados!);
    }

    [Fact(DisplayName = "Edital com endereço ilegível fica fora da lista sem derrubar o detalhe")]
    public async Task Detalhe_EditalComEnderecoIlegivel_FicaForaDaLista()
    {
        Guid processoId = Guid.CreateVersion7();
        CertameDivulgado divulgado = Divulgado(processoId, Projecao(processoId));
        AtoDivulgado abertura = new(Guid.CreateVersion7(), 1, "acervo/sem-esquema.pdf");
        AtoDivulgado retificacao = new(Guid.CreateVersion7(), 2, "https://acervo.teste/retificacao.pdf");
        Registrar(divulgado, abertura);
        Registrar(divulgado, retificacao);
        Result<CertamePublicadoDto> resultado = await LerCertameDivulgado(processoId, divulgado);

        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.EditaisPublicados!.Select(static e => e.AtoId).Should().Equal(retificacao.AtoId);
    }

    [Fact(DisplayName = "Documento divulgado antes dos editais por versão continua legível e responde com a lista")]
    public async Task Detalhe_DocumentoSemOCampoNovo_ContinuaLegivel()
    {
        // O documento guardado é antigo: não tem a propriedade, e a leitura não
        // pode tratá-la como obrigatória nem deixá-lo ilegível.
        Guid processoId = Guid.CreateVersion7();
        string documento = JsonSerializer.Serialize(Projecao(processoId), ProjecaoDoCertamePublicado.OpcoesDoDocumento);
        documento.Should().NotContain("editaisPublicados");
        ICertameDivulgadoRepository repository = Substitute.For<ICertameDivulgadoRepository>();
        repository.ObterParaLeituraAsync(processoId, Arg.Any<CancellationToken>())
            .Returns(Divulgado(processoId, Projecao(processoId)));

        Result<CertamePublicadoDto> resultado = await ObterCertamePublicadoQueryHandler.Handle(
            new ObterCertamePublicadoQuery(processoId, Agora), repository, CancellationToken.None);

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        resultado.Value!.EditaisPublicados.Should().NotBeNull().And.BeEmpty();
    }

    [Fact(DisplayName = "O selo do detalhe muda quando entra um edital, com o mesmo documento divulgado")]
    public void Selo_MudaQuandoEntraEdital()
    {
        CertamePublicadoDto certame = Projecao(Guid.CreateVersion7()) with { Situacao = CodigoComRotulo<SituacaoDoCertame>.De(SituacaoDoCertame.InscricoesAbertas) };
        EditalPublicadoCertameDto abertura = new(Guid.CreateVersion7(), new Uri("https://acervo.teste/abertura.pdf"), []);
        EditalPublicadoCertameDto retificacao = new(Guid.CreateVersion7(), new Uri("https://acervo.teste/retificacao.pdf"), []);

        string um = SeloDoCertamePublicado.De(certame with { EditaisPublicados = [abertura] });
        string dois = SeloDoCertamePublicado.De(certame with { EditaisPublicados = [abertura, retificacao] });

        dois.Should().NotBe(um);
        SeloDoCertamePublicado.De(certame with { EditaisPublicados = [abertura] }).Should().Be(um, "o selo é estável para a mesma lista");
    }

    [Fact(DisplayName = "O selo do detalhe muda quando muda um anexo do edital, com o mesmo endereço do edital")]
    public void Selo_MudaQuandoMudaUmAnexo()
    {
        CertamePublicadoDto certame = Projecao(Guid.CreateVersion7()) with { Situacao = CodigoComRotulo<SituacaoDoCertame>.De(SituacaoDoCertame.InscricoesAbertas) };
        Guid ato = Guid.CreateVersion7();
        DocumentoDoAtoCertameDto anexo = new("anexo", "Quadro.pdf", "application/pdf", 10, new string('a', 64), new Uri("https://acervo.teste/q.pdf"));
        EditalPublicadoCertameDto semAnexo = new(ato, new Uri("https://acervo.teste/e.pdf"), []);

        string sem = SeloDoCertamePublicado.De(certame with { EditaisPublicados = [semAnexo] });
        string com = SeloDoCertamePublicado.De(certame with { EditaisPublicados = [semAnexo with { Documentos = [anexo] }] });
        string trocado = SeloDoCertamePublicado.De(certame with { EditaisPublicados = [semAnexo with { Documentos = [anexo with { HashSha256 = new string('b', 64) }] }] });

        com.Should().NotBe(sem);
        trocado.Should().NotBe(com);
    }

    [Fact(DisplayName = "A vitrine devolve a página inteira: não há descarte depois de formada")]
    public async Task Handle_QuandoHaVariosDivulgados_DeveDevolverAPaginaInteira()
    {
        Guid a = Guid.CreateVersion7();
        Guid b = Guid.CreateVersion7();
        ICertameDivulgadoRepository repository = RepositorioComVitrine(a, b);

        ListarCertamesPublicadosResult resultado = (await ListarCertamesPublicadosQueryHandler.Handle(
            Consulta(), repository, CancellationToken.None)).Value!;

        resultado.Items.Should().HaveCount(4);
        resultado.Items.Select(static i => i.ProcessoSeletivoId).Should().ContainInOrder(a, b);
    }

    [Theory(DisplayName = "A situação do item é resolvida no servidor, contra o instante da navegação")]
    [InlineData(5, 30, SituacaoDoCertame.EmBreve)]
    [InlineData(-1, 30, SituacaoDoCertame.InscricoesAbertas)]
    [InlineData(-1, 3, SituacaoDoCertame.UltimosDias)]
    [InlineData(-30, -1, SituacaoDoCertame.Encerradas)]
    public async Task Handle_QuandoPeriodoEmCadaPonto_DeveMarcarASituacaoDoInstante(int diasAteAbrir, int diasAteFechar, SituacaoDoCertame esperada)
    {
        // O fuso de quem lê não decide prazo de edital, e o período tem dois lados: um edital
        // publicado antes de a inscrição abrir não está recebendo inscrição.
        Guid processoId = Guid.CreateVersion7();
        CertameDivulgado linha = Divulgado(
            processoId, Projecao(processoId),
            inscricoesDe: Agora.AddDays(diasAteAbrir), inscricoesAte: Agora.AddDays(diasAteFechar));
        ICertameDivulgadoRepository repository = RepositorioComCertameNaVitrine(linha);

        ListarCertamesPublicadosResult resultado = (await ListarCertamesPublicadosQueryHandler.Handle(
            Consulta(), repository, CancellationToken.None)).Value!;

        resultado.Items.Single(i => i.ProcessoSeletivoId == processoId).Situacao.Should().Be(CodigoComRotulo<SituacaoDoCertame>.De(esperada));
    }

    [Fact(DisplayName = "Contadores só são calculados quando pedidos")]
    public async Task Handle_QuandoNaoPedeContadores_DeveOmitiLos()
    {
        // Contar é percurso a mais sobre a coleção inteira, e o cursor preserva o parâmetro: quem
        // pede uma vez pagaria em toda página. Quem decide é a consulta, e o repositório responde
        // ao que ela pediu — por isso o dublê devolve os números só quando o sinalizador chega.
        ICertameDivulgadoRepository repository = RepositorioComVitrine(Guid.CreateVersion7());

        ListarCertamesPublicadosResult sem = (await ListarCertamesPublicadosQueryHandler.Handle(
            Consulta(), repository, CancellationToken.None)).Value!;
        ListarCertamesPublicadosResult com = (await ListarCertamesPublicadosQueryHandler.Handle(
            Consulta(incluirContadores: true), repository, CancellationToken.None)).Value!;

        sem.Contadores.Should().BeNull();
        com.Contadores.Should().Be(new ContadoresDaVitrine(7, 12, 3, 40));
    }

    [Fact(DisplayName = "A revisão da consulta passa do repositório ao resultado sem alteração")]
    public async Task Handle_DeveRepassarARevisaoDaConsulta()
    {
        // O valor é opaco para a aplicação: quem o deriva é a consulta, que enxerga o filtro
        // inteiro. Recalculá-lo ou omiti-lo aqui faria o cabeçalho da vitrine deixar de avisar que
        // a coleção avançou.
        ICertameDivulgadoRepository repository = RepositorioComVitrine(Guid.CreateVersion7());

        ListarCertamesPublicadosResult resultado = (await ListarCertamesPublicadosQueryHandler.Handle(
            Consulta(), repository, CancellationToken.None)).Value!;

        resultado.Revisao.Should().Be(RevisaoDaConsulta);
    }

    [Fact]
    public async Task Handle_QuandoVoltaAoInicio_ComItensProvisoriosECursorDoBanco()
    {
        Guid id = Guid.CreateVersion7();
        ICertameDivulgadoRepository repository = RepositorioComVitrine(id);
        ListarCertamesPublicadosQuery consulta = Consulta() with { AfterSortKey = "chave", Limit = 1, Ordenacao = [new SortField("nome", SortDirection.Descending)] };
        ListarCertamesPublicadosResult resultado = (await ListarCertamesPublicadosQueryHandler.Handle(consulta, repository, CancellationToken.None)).Value!;
        resultado.Items.Should().HaveCount(3);
        resultado.Items.Select(i => i.Numero).Take(2).Should().Equal("50/2026", "51/2026");
        resultado.Proximo.Should().Be(("ancora", id));
    }

    [Fact]
    public async Task Handle_QuandoHaPaginaAnterior_NaoIncluiProvisorios()
    {
        Guid id = Guid.CreateVersion7();
        CertameDivulgado linha = Divulgado(id, Projecao(id));
        ICertameDivulgadoRepository repository = Substitute.For<ICertameDivulgadoRepository>();
        repository.ListarVitrineAsync(Arg.Any<ConsultaDosCertamesPublicados>(), Arg.Any<string?>(), Arg.Any<Guid?>(),
            Arg.Any<int>(), Arg.Any<PaginationDirection>(), Arg.Any<CancellationToken>())
            .Returns(new PaginaDaVitrine([linha], Agora, ("anterior", id), null, null, RevisaoDaConsulta));
        ListarCertamesPublicadosQuery consulta = Consulta() with { AfterSortKey = "chave" };
        ListarCertamesPublicadosResult resultado = (await ListarCertamesPublicadosQueryHandler.Handle(consulta, repository, CancellationToken.None)).Value!;
        resultado.Items.Should().ContainSingle().Which.ProcessoSeletivoId.Should().Be(id);
    }

    private static async Task<Result<CertamePublicadoDto>> LerCertameDivulgado(Guid processoId, CertameDivulgado divulgado)
    {
        ICertameDivulgadoRepository repository = Substitute.For<ICertameDivulgadoRepository>();
        repository.ObterParaLeituraAsync(processoId, Arg.Any<CancellationToken>()).Returns(divulgado);
        return await ObterCertamePublicadoQueryHandler.Handle(
            new ObterCertamePublicadoQuery(processoId, Agora), repository, CancellationToken.None);
    }

    private static void ConferirDocumentosDosEditais(IReadOnlyList<EditalPublicadoCertameDto> editais)
    {
        editais[0].Documentos.Should().BeEmpty();
        editais[1].Documentos.Select(static d => (d.Papel, d.Nome, d.TamanhoBytes, d.UrlDownload.OriginalString)).Should().Equal(
            ("principal", "edital.pdf", 1200L, "https://acervo.teste/retificacao.pdf"),
            ("anexo", "Quadro de vagas.docx", 800L, "https://acervo.teste/quadro.docx"));
    }

    private static ICertameDivulgadoRepository RepositorioComCertameNaVitrine(CertameDivulgado certame)
    {
        ICertameDivulgadoRepository repository = Substitute.For<ICertameDivulgadoRepository>();
        repository.ListarVitrineAsync(
                Arg.Any<ConsultaDosCertamesPublicados>(), Arg.Any<string?>(), Arg.Any<Guid?>(), Arg.Any<int>(),
                Arg.Any<PaginationDirection>(), Arg.Any<CancellationToken>())
            .Returns(new PaginaDaVitrine([certame], Agora, null, null, null, RevisaoDaConsulta));
        return repository;
    }

    private static AtoDivulgado EditalComAnexos()
    {
        return new(
            Guid.CreateVersion7(),
            2,
            "https://acervo.teste/retificacao.pdf",
            [
                new DocumentoDivulgado(PapelDoDocumentoDivulgado.Principal, "edital.pdf", "application/pdf", 1200, new string('a', 64), "https://acervo.teste/retificacao.pdf"),
                new DocumentoDivulgado(PapelDoDocumentoDivulgado.Anexo, "Quadro de vagas.docx", "application/vnd.openxmlformats-officedocument.wordprocessingml.document", 800, new string('b', 64), "https://acervo.teste/quadro.docx"),
                new DocumentoDivulgado(PapelDoDocumentoDivulgado.Anexo, "Sem endereço.pdf", "application/pdf", 10, new string('c', 64), "acervo/sem-esquema.pdf"),
            ]);
    }

    private const string RevisaoDaConsulta = "revisao-da-consulta";

    private static ListarCertamesPublicadosQuery Consulta(bool incluirContadores = false) =>
        new(Agora, new FiltroDosCertamesPublicados(), [], null, null, 20, PaginationDirection.Next, incluirContadores);

    private static ICertameDivulgadoRepository RepositorioComVitrine(params Guid[] processoIds)
    {
        ICertameDivulgadoRepository repository = Substitute.For<ICertameDivulgadoRepository>();
        CertameDivulgado[] linhas = [.. processoIds.Select(id => Divulgado(id, Projecao(id)))];
        repository.ListarVitrineAsync(
                Arg.Any<ConsultaDosCertamesPublicados>(), Arg.Any<string?>(), Arg.Any<Guid?>(), Arg.Any<int>(),
                Arg.Any<PaginationDirection>(), Arg.Any<CancellationToken>())
            .Returns(chamada => new PaginaDaVitrine(
                linhas,
                Agora,
                null,
                ("ancora", processoIds[^1]),
                chamada.ArgAt<ConsultaDosCertamesPublicados>(0).IncluirContadores ? new ContadoresDaVitrine(5, 12, 3, 40) : null,
                RevisaoDaConsulta));
        return repository;
    }
}
