namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.AnexosDoEdital;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Os anexos da versão que nasce: o que o administrador pede é conferido contra os documentos do
/// processo, e a identidade do anexo que continua o mesmo atravessa a retificação.
/// </summary>
public sealed class ConferenciaDosAnexosDoEditalTests
{
    private static readonly Guid ProcessoId = Guid.CreateVersion7();

    [Fact(DisplayName = "Sem anexos pedidos, a versão nova herda os da vigente sem consultar documento")]
    public async Task SemPedido_HerdaOsDaVigente()
    {
        AnexoDoEdital vigente = AnexoVigente(Documento("Quadro", TiposDeMidiaDeArquivo.Pdf));
        IDocumentoAPublicarRepository repositorio = Substitute.For<IDocumentoAPublicarRepository>();

        AnexosConferidos resultado = await new ConferenciaDosAnexosDoEdital(repositorio)
            .ConferirAsync(ProcessoId, null, [vigente], CancellationToken.None);

        resultado.Aceitos.Should().Equal(vigente);
        resultado.Recusas.Should().BeEmpty();
        await repositorio.DidNotReceiveWithAnyArgs().ListarDoProcessoAsync(default, default!, default);
    }

    [Fact]
    public async Task ConferirAsync_HerdadosComNomesRepetidos_RecusaCadaOcorrenciaAdicional()
    {
        AnexoDoEdital primeiro = AnexoVigente(Documento("Quadro", TiposDeMidiaDeArquivo.Pdf));
        AnexoDoEdital segundo = primeiro with { Id = Guid.NewGuid(), DocumentoId = Guid.NewGuid() };
        AnexosConferidos resultado = await new ConferenciaDosAnexosDoEdital(Substitute.For<IDocumentoAPublicarRepository>())
            .ConferirAsync(ProcessoId, null, [primeiro, segundo, segundo], CancellationToken.None);

        resultado.Recusas.Select(static r => (r.Field, r.Error.Code, r.Error.Message)).Should().Equal(
            ("anexos", AtoDoProcessoErrorCodes.AnexoNomeRepetido, "A versão em vigor do edital tem mais de um anexo chamado 'Quadro.pdf'. Envie na retificação a lista de anexos com nomes diferentes."),
            ("anexos", AtoDoProcessoErrorCodes.AnexoNomeRepetido, "A versão em vigor do edital tem mais de um anexo chamado 'Quadro.pdf'. Envie na retificação a lista de anexos com nomes diferentes."));
    }

    [Fact]
    public async Task ConferirAsync_HerdadosComNomesDistintos_Aceita()
    {
        AnexoDoEdital primeiro = AnexoVigente(Documento("Quadro", TiposDeMidiaDeArquivo.Pdf));
        AnexoDoEdital segundo = AnexoVigente(Documento("Cronograma", TiposDeMidiaDeArquivo.Pdf));
        AnexosConferidos resultado = await new ConferenciaDosAnexosDoEdital(Substitute.For<IDocumentoAPublicarRepository>())
            .ConferirAsync(ProcessoId, null, [primeiro, segundo], CancellationToken.None);
        resultado.Aceitos.Should().Equal(primeiro, segundo);
        resultado.Recusas.Should().BeEmpty();
    }

    [Fact(DisplayName = "Lista vazia retira todos os anexos da vigente")]
    public async Task ListaVazia_RetiraTodos()
    {
        AnexoDoEdital vigente = AnexoVigente(Documento("Quadro", TiposDeMidiaDeArquivo.Pdf));

        AnexosConferidos resultado = await ConferirAsync([], [vigente]);

        resultado.Aceitos.Should().BeEmpty();
    }

    [Fact(DisplayName = "Anexo com o mesmo documento e o mesmo nome mantém a identidade; trocado ou renomeado ganha outra")]
    public async Task Identidade_MantidaSoQuandoNadaMuda()
    {
        (DocumentoAPublicar quadro, AnexoDoEdital vigenteQuadro) = DocumentoEAnexoVigente("Quadro");
        (DocumentoAPublicar cronograma, AnexoDoEdital vigenteCronograma) = DocumentoEAnexoVigente("Cronograma");
        DocumentoAPublicar quadroNovo = Documento("Quadro", TiposDeMidiaDeArquivo.Pdf);

        AnexosConferidos resultado = await ConferirAsync(
            AnexosSolicitadosNaRetificacao(quadro, cronograma, quadroNovo),
            [vigenteQuadro, vigenteCronograma],
            quadro, cronograma, quadroNovo);

        IReadOnlyList<AnexoDoEdital> anexos = resultado.Aceitos;
        anexos[0].Id.Should().Be(vigenteQuadro.Id, "mesmo documento e mesmo nome: o endereço divulgado continua o mesmo anexo");
        anexos[1].Id.Should().NotBe(vigenteCronograma.Id, "renomeado é outro anexo");
        anexos[2].Id.Should().NotBe(vigenteQuadro.Id, "documento trocado é outro anexo");
        anexos.Select(static a => a.NomeArquivo).Should().Equal("Quadro.pdf", "Cronograma revisado.pdf", "Quadro novo.pdf");
    }

    [Fact(DisplayName = "Documento inexistente ou de outro processo é recusado com erro nomeado")]
    public async Task DocumentoInexistente_Recusa()
    {
        AnexosConferidos resultado = await ConferirAsync(
            [new AnexoSolicitadoDoEdital(Guid.CreateVersion7(), "Quadro")], []);

        FieldError recusa = resultado.Recusas.Should().ContainSingle().Subject;
        recusa.Field.Should().Be("anexos[0].documentoId");
        recusa.Error.Code.Should().Be(AnexoDoEditalErrorCodes.NaoEncontrado);
        recusa.Error.Message.Should().Be("Um dos documentos da lista não é um anexo disponível deste processo. Escolha só anexos enviados a este processo.");
    }

    [Fact(DisplayName = "Cada anexo recusado traz a sua recusa, apontando a posição dele no pedido")]
    public async Task DocumentosInexistentes_AcumulamUmaRecusaPorAnexo()
    {
        DocumentoAPublicar existente = Documento("Quadro", TiposDeMidiaDeArquivo.Pdf);

        AnexosConferidos resultado = await ConferirAsync(
            [
                new AnexoSolicitadoDoEdital(Guid.CreateVersion7(), "Primeiro"),
                new AnexoSolicitadoDoEdital(existente.Id, "Quadro"),
                new AnexoSolicitadoDoEdital(Guid.CreateVersion7(), "Terceiro"),
            ],
            [],
            existente);

        resultado.Recusas.Select(static e => e.Field).Should().Equal("anexos[0].documentoId", "anexos[2].documentoId");
        resultado.Recusas.Should().OnlyContain(static e => e.Error.Code == AnexoDoEditalErrorCodes.NaoEncontrado);
    }

    [Fact(DisplayName = "A conferência recusa nomes inválidos sem documento e com documento não encontrado")]
    public async Task ConferirAsync_DocumentosAusentesENomesInvalidos_AcumulaRecusas()
    {
        AnexosConferidos resultado = await ConferirAsync([new(null, ""), new(Guid.NewGuid(), "a/b")], []);

        resultado.Recusas.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("anexos[0].nome", AnexoDoEditalErrorCodes.NomeInvalido),
            ("anexos[1].documentoId", AnexoDoEditalErrorCodes.NaoEncontrado),
            ("anexos[1].nome", AnexoDoEditalErrorCodes.NomeInvalido));
    }

    [Fact(DisplayName = "A conferência verifica limite e Unicode mesmo sem documento")]
    public async Task ConferirAsync_SemDocumento_ConfereLimiteEUnicode()
    {
        AnexosConferidos resultado = await ConferirAsync(
            [new(null, new string('a', 121)), new(null, "\uD800"), new(null, new string('a', 120))], []);

        resultado.Recusas.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("anexos[0].nome", AnexoDoEditalErrorCodes.NomeInvalido),
            ("anexos[1].nome", AnexoDoEditalErrorCodes.NomeInvalido));
    }

    [Fact(DisplayName = "Documento ainda pendente é recusado com erro nomeado")]
    public async Task DocumentoPendente_Recusa()
    {
        DocumentoAPublicar pendente = Documento("Quadro", TiposDeMidiaDeArquivo.Pdf, confirmado: false);

        AnexosConferidos resultado = await ConferirAsync(
            [new AnexoSolicitadoDoEdital(pendente.Id, "Quadro")], [], pendente);

        resultado.Recusas.Select(static e => e.Error.Code).Should().Equal(AnexoDoEditalErrorCodes.NaoConfirmado);
    }

    [Theory(DisplayName = "Documento enviado como edital ou como documento de ato não é aceito como anexo")]
    [InlineData(FinalidadeDoDocumento.DocumentoDoEdital)]
    [InlineData(FinalidadeDoDocumento.DocumentoDeAto)]
    public async Task OutraFinalidade_Recusa(FinalidadeDoDocumento finalidade)
    {
        DocumentoAPublicar documento = Documento("Quadro", TiposDeMidiaDeArquivo.Pdf, finalidade: finalidade);

        AnexosConferidos resultado = await ConferirAsync(
            [new AnexoSolicitadoDoEdital(documento.Id, "Quadro")], [], documento);

        resultado.Recusas.Select(static e => e.Error.Code).Should().Equal(AnexoDoEditalErrorCodes.FinalidadeIncompativel);
    }

    [Fact(DisplayName = "Finalidade incompatível prevalece sobre documento não confirmado e nome com substituto isolado")]
    public void Criar_OutraFinalidadeENomeComSubstitutoIsolado_RecusaFinalidade()
    {
        DocumentoAPublicar documento = Documento("Quadro", TiposDeMidiaDeArquivo.Pdf, confirmado: false, finalidade: FinalidadeDoDocumento.DocumentoDoEdital);

        Result<AnexoDoEdital> resultado = AnexoDoEdital.Criar(Guid.CreateVersion7(), documento, "Quadro\uD800");

        resultado.Error!.Code.Should().Be(AnexoDoEditalErrorCodes.FinalidadeIncompativel);
    }

    [Fact(DisplayName = "Documento não confirmado prevalece sobre nome com substituto isolado")]
    public void Criar_NaoConfirmadoENomeComSubstitutoIsolado_RecusaDocumentoNaoConfirmado()
    {
        DocumentoAPublicar documento = Documento("Quadro", TiposDeMidiaDeArquivo.Pdf, confirmado: false);

        Result<AnexoDoEdital> resultado = AnexoDoEdital.Criar(Guid.CreateVersion7(), documento, "Quadro\uD800");

        resultado.Error!.Code.Should().Be(AnexoDoEditalErrorCodes.NaoConfirmado);
    }

    [Fact]
    public void Criar_ConfirmadoENomeComSubstitutoIsolado_RecusaNome()
    {
        DocumentoAPublicar documento = Documento("Quadro", TiposDeMidiaDeArquivo.Pdf);

        Result<AnexoDoEdital> resultado = AnexoDoEdital.Criar(Guid.CreateVersion7(), documento, "Quadro\uD800");

        resultado.Error!.Code.Should().Be(AnexoDoEditalErrorCodes.NomeInvalido);
    }

    [Fact(DisplayName = "Nome que o download não aceita é recusado com erro nomeado")]
    public async Task NomeInvalido_Recusa()
    {
        DocumentoAPublicar documento = Documento("Quadro", TiposDeMidiaDeArquivo.Pdf);

        AnexosConferidos resultado = await ConferirAsync(
            [new AnexoSolicitadoDoEdital(documento.Id, "a/b")], [], documento);

        resultado.Recusas.Select(static e => e.Error.Code).Should().Equal(AnexoDoEditalErrorCodes.NomeInvalido);
    }

    [Fact(DisplayName = "As recusas de nome e de documento apontam o campo do anexo na posição em que ele veio no pedido")]
    public async Task RecusasDeNomeEDeDocumento_ApontamOCampoDoItem()
    {
        DocumentoAPublicar primeiro = Documento("Quadro", TiposDeMidiaDeArquivo.Pdf);
        DocumentoAPublicar segundo = Documento("Cronograma", TiposDeMidiaDeArquivo.Pdf);
        DocumentoAPublicar pendente = Documento("Pendente", TiposDeMidiaDeArquivo.Pdf, confirmado: false);

        AnexosConferidos resultado = await ConferirAsync(
            [new(primeiro.Id, "a/b"), new(pendente.Id, "Pendente"), new(segundo.Id, "c/d")], [], primeiro, segundo, pendente);

        resultado.Recusas.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("anexos[0].nome", AnexoDoEditalErrorCodes.NomeInvalido),
            ("anexos[1].documentoId", AnexoDoEditalErrorCodes.NaoConfirmado),
            ("anexos[2].nome", AnexoDoEditalErrorCodes.NomeInvalido));
    }

    [Fact(DisplayName = "O documento ausente não é consultado, e os demais anexos mantêm a posição que têm no pedido")]
    public async Task AnexoSemDocumento_NaoEscondeAsRecusasDosDemais()
    {
        DocumentoAPublicar segundo = Documento("Quadro", TiposDeMidiaDeArquivo.Pdf);

        AnexosConferidos resultado = await ConferirAsync(
            [new AnexoSolicitadoDoEdital(null, "Primeiro"), new AnexoSolicitadoDoEdital(segundo.Id, "a/b")],
            [],
            segundo);

        resultado.Recusas.Select(static e => (e.Field, e.Error.Code)).Should().Equal(("anexos[1].nome", AnexoDoEditalErrorCodes.NomeInvalido));
    }

    [Fact(DisplayName = "O documento recusado e o nome inválido do mesmo anexo saem juntos, cada um no seu campo")]
    public async Task DocumentoNaoConfirmadoENomeInvalido_SomamAsDuasRecusas()
    {
        DocumentoAPublicar pendente = Documento("Quadro", TiposDeMidiaDeArquivo.Pdf, confirmado: false);

        AnexosConferidos resultado = await ConferirAsync(
            [new AnexoSolicitadoDoEdital(pendente.Id, "a/b")], [], pendente);

        resultado.Recusas.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("anexos[0].documentoId", AnexoDoEditalErrorCodes.NaoConfirmado),
            ("anexos[0].nome", AnexoDoEditalErrorCodes.NomeInvalido));
    }

    [Fact(DisplayName = "Mais anexos que o limite apontam o campo anexos e somam com a recusa de cada anexo, inclusive dos acima do máximo")]
    public async Task AcimaDoLimite_SomaComAsRecusasDeCadaAnexo()
    {
        DocumentoAPublicar[] documentos = DocumentosAcimaDoLimite(primeiroPendente: true);
        AnexoSolicitadoDoEdital[] pedidos = [.. documentos.Select(static d => new AnexoSolicitadoDoEdital(d.Id, d.NomeArquivo))];
        pedidos[^1] = pedidos[^1] with { Nome = "a/b" };

        AnexosConferidos resultado = await ConferirAsync(pedidos, [], documentos);

        resultado.Recusas.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("anexos", AnexoDoEditalErrorCodes.QuantidadeExcedida),
            ("anexos[0].documentoId", AnexoDoEditalErrorCodes.NaoConfirmado),
            ($"anexos[{AnexoDoEdital.QuantidadeMaxima}].nome", AnexoDoEditalErrorCodes.NomeInvalido));
        resultado.Aceitos.Should().HaveCount(AnexoDoEdital.QuantidadeMaxima - 1, "o anexo só com nome inválido sai dos aceitos, como o não confirmado");
    }

    [Fact(DisplayName = "Mais anexos que o limite, todos válidos, recusam só a quantidade, no campo anexos")]
    public async Task AcimaDoLimite_TodosValidos_RecusaSoAQuantidade()
    {
        DocumentoAPublicar[] documentos = DocumentosAcimaDoLimite(primeiroPendente: false);

        AnexosConferidos resultado = await ConferirAsync([.. documentos.Select(static d => new AnexoSolicitadoDoEdital(d.Id, d.NomeArquivo))], [], documentos);

        resultado.Recusas.Select(static e => (e.Field, e.Error.Code)).Should().Equal(("anexos", AnexoDoEditalErrorCodes.QuantidadeExcedida));
    }

    [Fact]
    public async Task ConferirAsync_TodasAsRecusasDaLista_SeguemAMesmaOrdemDoEnvioDaLista()
    {
        DocumentoAPublicar[] documentos = [.. Enumerable.Range(0, 19).Select(_ => Documento("arquivo", TiposDeMidiaDeArquivo.Pdf))];
        AnexoSolicitadoDoEdital[] pedidos = PedidosComDefeitos(documentos);
        Result lista = new ListaDeAnexosDoEdital([.. documentos, Documento("arquivo", TiposDeMidiaDeArquivo.Pdf)]).DefinirOrdemENomes(pedidos);
        AnexosConferidos conferidos = await ConferirAsync(pedidos, [], documentos);
        (string?, string)[] daPublicacao = [.. conferidos.Recusas.Select(static e => (e.Field, e.Error.Code))];

        daPublicacao.Should().Equal([("anexos", AnexoDoEditalErrorCodes.QuantidadeExcedida),
            ("anexos[0].documentoId", AnexoDoEditalErrorCodes.NaoEncontrado),
            ("anexos[1].nome", AnexoDoEditalErrorCodes.NomeInvalido),
            ("anexos[2].documentoId", AnexoDoEditalErrorCodes.Repetido),
            .. Enumerable.Range(4, 17).Select(static i => ($"anexos[{i}].nome", AtoDoProcessoErrorCodes.AnexoNomeRepetido))]);
        lista.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal([.. daPublicacao, ("anexos", AnexoDoEditalErrorCodes.ListaIncompleta)]);
    }

    private static AnexoSolicitadoDoEdital[] PedidosComDefeitos(DocumentoAPublicar[] documentos) =>
    [
        new(Guid.NewGuid(), "Ausente"), new(documentos[0].Id, "nome/invalido"), new(documentos[0].Id, "Outro"),
        .. documentos.Skip(1).Select(static d => new AnexoSolicitadoDoEdital(d.Id, "Nome")),
    ];

    private static DocumentoAPublicar[] DocumentosAcimaDoLimite(bool primeiroPendente) =>
        [.. Enumerable.Range(0, AnexoDoEdital.QuantidadeMaxima + 1)
            .Select(i => Documento($"Anexo {i}", TiposDeMidiaDeArquivo.Pdf, confirmado: !(primeiroPendente && i == 0)))];

    private static Task<AnexosConferidos> ConferirAsync(
        IReadOnlyList<AnexoSolicitadoDoEdital> pedidos,
        IReadOnlyList<AnexoDoEdital> vigentes,
        params DocumentoAPublicar[] armazenados)
    {
        IDocumentoAPublicarRepository repositorio = Substitute.For<IDocumentoAPublicarRepository>();
        repositorio.ListarDoProcessoAsync(ProcessoId, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(armazenados);

        return new ConferenciaDosAnexosDoEdital(repositorio).ConferirAsync(ProcessoId, pedidos, vigentes, CancellationToken.None);
    }

    private static AnexoDoEdital AnexoVigente(DocumentoAPublicar documento) =>
        AnexoDoEdital.Criar(Guid.CreateVersion7(), documento, documento.NomeArquivo).Value!;

    private static (DocumentoAPublicar Documento, AnexoDoEdital Anexo) DocumentoEAnexoVigente(string nome)
    {
        DocumentoAPublicar documento = Documento(nome, TiposDeMidiaDeArquivo.Pdf);
        return (documento, AnexoVigente(documento));
    }

    private static AnexoSolicitadoDoEdital[] AnexosSolicitadosNaRetificacao(
        DocumentoAPublicar quadro, DocumentoAPublicar cronograma, DocumentoAPublicar quadroNovo) =>
        [
            new(quadro.Id, "Quadro"),
            new(cronograma.Id, "Cronograma revisado"),
            new(quadroNovo.Id, "Quadro novo"),
        ];

    private static DocumentoAPublicar Documento(
        string nome,
        string tipoDeMidia,
        bool confirmado = true,
        FinalidadeDoDocumento finalidade = FinalidadeDoDocumento.AnexoDoEdital)
    {
        DocumentoAPublicar documento = DocumentoAPublicar.IniciarPendente(
            ProcessoId, finalidade, nome, tipoDeMidia, TimeProvider.System, TimeSpan.FromMinutes(15)).Value!;
        if (confirmado)
        {
            new Unifesspa.UniPlus.Testes.Compartilhado.DocumentoAPublicarConfirmadoDeTeste(documento).Confirmar(1024, new string('a', 64), TimeProvider.System).IsSuccess.Should().BeTrue();
        }

        return documento;
    }
}
