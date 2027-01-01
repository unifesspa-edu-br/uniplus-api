namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DocumentosDoResultado;

using AwesomeAssertions;

using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Assinantes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;

using static PedidoDeTeste;

public sealed class RegistroDoPedidoDoDocumentoTests
{
    private static readonly DateTimeOffset Agora = PedidoEm.AddMinutes(5);

    private readonly List<string> _passos = [];
    private readonly IDocumentosDoResultadoRepository _documentos = Substitute.For<IDocumentosDoResultadoRepository>();
    private readonly IUnitOfWork _unidade = Substitute.For<IUnitOfWork>();
    private readonly IUserContext _usuario = Substitute.For<IUserContext>();
    private readonly FakeTimeProvider _relogio = new(Agora);
    private readonly OrigemDeTeste _origem;
    private DocumentoDoResultado? _novo;

    public RegistroDoPedidoDoDocumentoTests()
    {
        _origem = new(_passos);
        _usuario.UserId.Returns("conta-de-quem-pede");
        _usuario.NomeCompleto.Returns("Servidor de Teste");
        _unidade.When(static unidade => unidade.SalvarAlteracoesAsync(Arg.Any<CancellationToken>())).Do(_ => _passos.Add("salvar"));
        _documentos.When(static documentos => documentos.Adicionar(Arg.Any<DocumentoDoResultado>())).Do(chamada =>
        {
            _passos.Add("adicionar");
            _novo = chamada.Arg<DocumentoDoResultado>();
        });
    }

    [Fact(DisplayName = "Sem documento na lista, registra um em geração e devolve a mensagem que o gera")]
    public async Task Registrar_ListaSemDocumento_PedeAGeracao()
    {
        ComOVigente(null);

        (Result<Guid> resposta, IEnumerable<object> mensagens) = await RegistrarAsync(Conferido());

        _passos.Should().Equal("travar o pedido", "reconferir", "procurar o vigente", "adicionar", "salvar");
        resposta.Value.Should().Be(_novo!.Id);
        mensagens.Should().Equal(new GerarDocumentoDoResultado(_novo.Id));
        (_novo.PedidoEm, _novo.PrazoAte, _novo.PedidoPorConta).Should().Be((Agora, Agora.AddMinutes(60), "conta-de-quem-pede"));
        _novo.ResumoDosDados.Should().Be(ResumoDoDocumento.ComAssinantes("dados-do-pedido", OrigemDeTeste.Assinantes.Aptos));
    }

    [Fact(DisplayName = "O instante do pedido é o lido depois da trava da origem")]
    public async Task Registrar_EsperaPelaTrava_UsaOInstanteDeDepois()
    {
        ComOVigente(null);
        _origem.AoTravarPedido = () => _relogio.Advance(TimeSpan.FromSeconds(20));

        await RegistrarAsync(Conferido());

        _origem.InstanteDaReconferencia.Should().Be(Agora.AddSeconds(20));
        _novo!.PedidoEm.Should().Be(Agora.AddSeconds(20));
    }

    [Theory(DisplayName = "O documento em geração ou pronto com os mesmos dados atende o pedido, sem gravar nem mandar gerar")]
    [InlineData(SituacaoDoDocumentoDoResultado.EmGeracao)]
    [InlineData(SituacaoDoDocumentoDoResultado.Pronto)]
    public async Task Registrar_DocumentoQueAtende_DevolveOMesmo(SituacaoDoDocumentoDoResultado situacao)
    {
        PedidoConferido pedido = Conferido();
        DocumentoDoResultado vigente = Na(situacao);
        ComOVigente(vigente);

        (Result<Guid> resposta, IEnumerable<object> mensagens) = await RegistrarAsync(pedido);

        resposta.Value.Should().Be(vigente.Id);
        mensagens.Should().BeEmpty();
        _passos.Should().Equal("travar o pedido", "reconferir", "procurar o vigente");
        vigente.Situacao.Should().Be(situacao);
    }

    [Theory(DisplayName = "Com dados diferentes, o documento que valia é encerrado e gravado antes de o novo ser adicionado")]
    [InlineData(SituacaoDoDocumentoDoResultado.EmGeracao, SituacaoDoDocumentoDoResultado.Descartado)]
    [InlineData(SituacaoDoDocumentoDoResultado.Pronto, SituacaoDoDocumentoDoResultado.Substituido)]
    public async Task Registrar_DadosDiferentes_EncerraEPedeOutro(
        SituacaoDoDocumentoDoResultado situacao, SituacaoDoDocumentoDoResultado encerrado)
    {
        DocumentoDoResultado vigente = Na(situacao);
        ComOVigente(vigente);

        (Result<Guid> resposta, IEnumerable<object> mensagens) = await RegistrarAsync(Conferido("dados-que-mudaram"));

        vigente.Situacao.Should().Be(encerrado);
        _passos.Should().Equal("travar o pedido", "reconferir", "procurar o vigente", "salvar", "adicionar", "salvar");
        resposta.Value.Should().NotBe(vigente.Id);
        mensagens.Should().Equal(new GerarDocumentoDoResultado(resposta.Value));
    }

    [Fact(DisplayName = "A geração que passou do prazo é registrada como falha, e outra é pedida mesmo com os mesmos dados")]
    public async Task Registrar_PrazoVencido_RegistraAFalhaEPedeOutro()
    {
        DocumentoDoResultado vigente = Documento();
        ComOVigente(vigente);
        _relogio.SetUtcNow(PrazoAte);

        (Result<Guid> resposta, IEnumerable<object> mensagens) = await RegistrarAsync(Conferido());

        (vigente.Situacao, vigente.Falha).Should().Be((SituacaoDoDocumentoDoResultado.Falhou, FalhaNaGeracaoDoDocumento.TempoEsgotado));
        _passos.Should().Equal("travar o pedido", "reconferir", "procurar o vigente", "salvar", "adicionar", "salvar");
        mensagens.Should().Equal(new GerarDocumentoDoResultado(resposta.Value));
    }

    [Fact(DisplayName = "O pedido com os mesmos dados devolve o documento pronto")]
    public async Task Registrar_MesmosDados_DevolveOMesmo()
    {
        DocumentoDoResultado vigente = Na(SituacaoDoDocumentoDoResultado.Pronto);
        ComOVigente(vigente);
        (Result<Guid> resposta, IEnumerable<object> mensagens) = await RegistrarAsync(Conferido());
        resposta.Value.Should().Be(vigente.Id);
        vigente.Situacao.Should().Be(SituacaoDoDocumentoDoResultado.Pronto);
        mensagens.Should().BeEmpty();
        _passos.Should().Equal("travar o pedido", "reconferir", "procurar o vigente");
    }

    [Fact(DisplayName = "Resultado já publicado impede outro pedido e conserva o documento pronto")]
    public async Task Registrar_Publicado_RecusaSemMudarDocumento()
    {
        DocumentoDoResultado vigente = Na(SituacaoDoDocumentoDoResultado.Pronto);
        ComOVigente(vigente);
        DomainError publicado = new(PublicacaoDoResultadoErrorCodes.ResultadoJaPublicado, "O resultado já foi publicado.");
        _origem.Reconferencia = Result<AssinantesDaEmissao>.ValidationFailure([new(null, publicado)]);
        (Result<Guid> resposta, IEnumerable<object> mensagens) = await RegistrarAsync(Conferido());
        resposta.Errors.Select(static erro => erro.Error.Code).Should().Equal(PublicacaoDoResultadoErrorCodes.ResultadoJaPublicado);
        vigente.Situacao.Should().Be(SituacaoDoDocumentoDoResultado.Pronto);
        mensagens.Should().BeEmpty();
        _passos.Should().Equal("travar o pedido", "reconferir");
    }

    [Fact(DisplayName = "As recusas da reconferência saem todas juntas, sem ler nem gravar documento")]
    public async Task Registrar_ReconferenciaRecusada_DevolveTodasAsRecusas()
    {
        DomainError publicado = new("teste.ja_publicado", "Já publicado.");
        DomainError semAssinante = new("teste.sem_assinante", "Sem assinante.");
        _origem.Reconferencia = Result<AssinantesDaEmissao>.ValidationFailure([new(null, publicado), new(null, semAssinante)]);

        (Result<Guid> resposta, IEnumerable<object> mensagens) = await RegistrarAsync(Conferido());

        resposta.Errors.Select(static erro => erro.Error).Should().Equal(publicado, semAssinante);
        mensagens.Should().BeEmpty();
        _passos.Should().Equal("travar o pedido", "reconferir");
    }

    private static DocumentoDoResultado Na(SituacaoDoDocumentoDoResultado situacao)
    {
        DocumentoDoResultado documento = Documento();
        if (situacao == SituacaoDoDocumentoDoResultado.Pronto)
            documento.Concluir(
            [
                Gerado(documento, AnexoDoResultado.Classificacao), Gerado(documento, AnexoDoResultado.ListaDeEspera),
                Gerado(documento, AnexoDoResultado.Classificacao, FormatoDeDocumento.Ods),
                Gerado(documento, AnexoDoResultado.ListaDeEspera, FormatoDeDocumento.Ods),
            ], PedidoEm);
        return documento;
    }

    private static Domain.ValueObjects.ArquivoGerado Gerado(
        DocumentoDoResultado documento, AnexoDoResultado anexo, FormatoDeDocumento formato = FormatoDeDocumento.Pdf)
    {
        DocumentoAPublicar registro = DocumentoAPublicar.IniciarGerado(documento.ProcessoSeletivoId, "anexo", formato, documento.PrazoAte);
        registro.RegistrarGerado(2048, new string('d', 64), PedidoEm);
        return new(anexo, 1, 1, registro, []);
    }

    private void ComOVigente(DocumentoDoResultado? vigente) => _documentos
        .ObterVigenteDaListaParaAlteracaoAsync(Arg.Any<OrigemDoDocumento>(), Arg.Any<Domain.ValueObjects.OcorrenciaDoItemDoEdital>(), Arg.Any<CancellationToken>())
        .Returns(_ =>
        {
            _passos.Add("procurar o vigente");
            return vigente;
        });

    private Task<(Result<Guid> Resposta, IEnumerable<object> Mensagens)> RegistrarAsync(PedidoConferido pedido) =>
        new RegistroDoPedidoDoDocumento(new OrigensDoDocumento(_origem, _origem), _documentos, _unidade, _relogio,
            Options.Create(new GeracaoDoDocumentoDoResultadoOptions())).RegistrarAsync(pedido, _usuario, CancellationToken.None);
}
