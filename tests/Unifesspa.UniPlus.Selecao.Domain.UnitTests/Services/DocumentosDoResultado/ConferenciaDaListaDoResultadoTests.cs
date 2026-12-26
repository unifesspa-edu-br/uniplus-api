namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services.DocumentosDoResultado;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.AtosDoProcesso;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Assinantes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ConferenciaDaListaDoResultadoTests
{
    private const string Campo = "documentoDoResultadoId";

    private static readonly DateTimeOffset NaPublicacao = CenarioDoCalculoNaPublicacao.Encerradas.AddMinutes(2);

    private readonly CenarioDoDocumentoDaClassificacao _cenario = new();
    private readonly IDocumentoAPublicarRepository _arquivos = Substitute.For<IDocumentoAPublicarRepository>();
    private readonly List<DocumentoAPublicar> _gravados = [];

    public ConferenciaDaListaDoResultadoTests() =>
        _arquivos.ListarDoProcessoAsync(default, default!, default).ReturnsForAnyArgs(chamada =>
            _gravados.Where(gravado => chamada.ArgAt<IReadOnlyCollection<Guid>>(1).Contains(gravado.Id)).Reverse().ToArray());

    [Fact(DisplayName = "O documento pronto entrega as planilhas na ordem dos anexos do resultado e os nomes de quem assina gravados nele")]
    public async Task Conferir_DocumentoPronto_PlanilhasEAssinantes()
    {
        DocumentoDoResultado documento = await ProntoAsync();

        ListaDoResultadoConferida lista = await ConferirAsync(Comando(documento.Id));

        lista.Recusas.Should().BeEmpty();
        lista.Planilhas.Select(static planilha => planilha.Nome).Should().Equal(
            "Resultado preliminar – Anexo I.ods", "Resultado preliminar – Anexo II.ods");
        lista.Planilhas.Select(static planilha => planilha.Documento.Formato).Should().OnlyContain(static formato => formato == FormatoDeDocumento.Ods);
        lista.Assinante.Should().Be(AssinantesDaEmissao.NomesNoAto(documento.AssinantesAptos()));
    }

    [Fact(DisplayName = "O documento que não existe no processo e no item do cálculo responde como não gerado")]
    public async Task Conferir_Inexistente_NaoGerado()
    {
        await ProntoAsync();
        Guid outro = Guid.CreateVersion7();

        ListaDoResultadoConferida lista = await ConferirAsync(Comando(outro));

        Causas(lista).Should().Equal((Campo, PublicacaoDoResultadoErrorCodes.DocumentoNaoGerado));
        lista.Planilhas.Should().BeEmpty();
        await _cenario.Documentos.Received(1).ObterDeCalculoDoItemAsync(
            _cenario.Item.ProcessoSeletivoId, _cenario.Item.ItemDoEdital, outro, Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "O documento de outro ciclo do item responde como não gerado")]
    public async Task Conferir_OutroCiclo_NaoGerado()
    {
        DocumentoDoResultado documento = await ProntoAsync();
        OcorrenciaDoItemDoEdital segundoCiclo = OcorrenciaDoItemDoEdital.Criar(
            _cenario.Item.ProcessoSeletivoId, _cenario.Item.ItemDoEdital, 2);

        ListaDoResultadoConferida lista = await ConferirAsync(
            Comando(documento.Id), new CalculoNaPublicacaoConferido([], new(_cenario.Calculo.Id, segundoCiclo)));

        Causas(lista).Should().Equal((Campo, PublicacaoDoResultadoErrorCodes.DocumentoNaoGerado));
    }

    [Theory(DisplayName = "O documento em geração, com falha ou descartado responde como não gerado, e o substituído como desatualizado")]
    [InlineData(SituacaoDoDocumentoDoResultado.EmGeracao, PublicacaoDoResultadoErrorCodes.DocumentoNaoGerado)]
    [InlineData(SituacaoDoDocumentoDoResultado.Falhou, PublicacaoDoResultadoErrorCodes.DocumentoNaoGerado)]
    [InlineData(SituacaoDoDocumentoDoResultado.Descartado, PublicacaoDoResultadoErrorCodes.DocumentoNaoGerado)]
    [InlineData(SituacaoDoDocumentoDoResultado.Substituido, PublicacaoDoResultadoErrorCodes.DocumentoDesatualizado)]
    public async Task Conferir_DocumentoQueNaoEstaPronto_Recusa(SituacaoDoDocumentoDoResultado situacao, string codigo)
    {
        DocumentoDoResultado documento = await PedidoAsync();
        if (situacao == SituacaoDoDocumentoDoResultado.Falhou)
            documento.Falhar(FalhaNaGeracaoDoDocumento.ServicoIndisponivel).Should().BeTrue();
        if (situacao == SituacaoDoDocumentoDoResultado.Descartado)
            documento.Descartar().Should().BeTrue();
        if (situacao == SituacaoDoDocumentoDoResultado.Substituido)
            (Concluir(documento) && documento.EncerrarPorNovaEmissao(NaPublicacao)).Should().BeTrue();

        Causas(await ConferirAsync(Comando(documento.Id))).Should().Equal((Campo, codigo));
    }

    [Fact(DisplayName = "O documento em geração cujo prazo venceu responde como não gerado")]
    public async Task Conferir_GeracaoComPrazoVencido_NaoGerado()
    {
        DocumentoDoResultado documento = await PedidoAsync();

        ListaDoResultadoConferida lista = await ConferirAsync(Comando(documento.Id), instante: documento.PrazoAte);

        Causas(lista).Should().Equal((Campo, PublicacaoDoResultadoErrorCodes.DocumentoNaoGerado));
    }

    [Fact(DisplayName = "O documento pronto cujos dados mudaram responde como desatualizado")]
    public async Task Conferir_DadosMudaram_Desatualizado()
    {
        DocumentoDoResultado documento = await ProntoAsync();
        _cenario.Nomes.LerGravadosAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns(static chamada =>
            chamada.ArgAt<IReadOnlyCollection<Guid>>(0).Select(static id => new NomeGravado(
                id, ConjuntoBasicoDaInscricao.Nome, JsonSerializer.Serialize("Pessoa Fictícia Corrigida"), false)).ToArray());

        Causas(await ConferirAsync(Comando(documento.Id))).Should().Equal((Campo, PublicacaoDoResultadoErrorCodes.DocumentoDesatualizado));
    }

    [Fact(DisplayName = "O documento de um cálculo anterior ao que será publicado responde como desatualizado")]
    public async Task Conferir_CalculoMaisNovo_Desatualizado()
    {
        DocumentoDoResultado documento = await ProntoAsync();
        Guid novo = Guid.CreateVersion7();
        _cenario.Publicacao.ComUltimo(_cenario.Publicacao.Ultimo with { Id = novo });

        ListaDoResultadoConferida lista = await ConferirAsync(
            Comando(documento.Id), new CalculoNaPublicacaoConferido([], new(novo, _cenario.Item)));

        Causas(lista).Should().Equal((Campo, PublicacaoDoResultadoErrorCodes.DocumentoDesatualizado));
    }

    [Theory(DisplayName = "Os anexos enviados e as planilhas somam até 22; acima disso o ato é recusado")]
    [InlineData(20, false)]
    [InlineData(21, true)]
    [InlineData(23, false)] // Os enviados sozinhos já passam, e a forma do pedido os recusa.
    public async Task Conferir_LimiteDeAnexos(int enviados, bool excede)
    {
        DocumentoDoResultado documento = await ProntoAsync();
        AnexoSolicitadoDoAto[] anexos = [.. Enumerable.Range(1, enviados).Select(static n => new AnexoSolicitadoDoAto(Guid.CreateVersion7(), $"anexo {n}"))];

        ListaDoResultadoConferida lista = await ConferirAsync(Comando(documento.Id) with { Anexos = anexos });

        (string?, string)[] esperadas = excede ? [("anexos", AtoDoProcessoErrorCodes.QuantidadeDeAnexosExcedida)] : [];
        Causas(lista).Should().Equal(esperadas);
    }

    [Fact(DisplayName = "O assinante enviado junto com o documento é recusado, junto das demais causas do documento")]
    public async Task Conferir_ComAssinanteNoPedido_Recusa()
    {
        DocumentoDoResultado documento = await ProntoAsync();

        Causas(await ConferirAsync(Comando(documento.Id) with { Assinante = "Diretora Fictícia" })).Should().Equal(
            ("assinante", PublicacaoDoResultadoErrorCodes.AssinanteDefinidoNaGeracao));
        Causas(await ConferirAsync(Comando(Guid.CreateVersion7()) with { Assinante = "Diretora Fictícia" })).Should().Equal(
            (Campo, PublicacaoDoResultadoErrorCodes.DocumentoNaoGerado),
            ("assinante", PublicacaoDoResultadoErrorCodes.AssinanteDefinidoNaGeracao));
    }

    [Theory(DisplayName = "No item que não exige cálculo, o documento não se aplica, e o assinante continua obrigatório")]
    [InlineData("Diretora Fictícia", false)]
    [InlineData(null, true)]
    public async Task Conferir_ItemSemCalculo_NaoSeAplica(string? assinante, bool faltaOAssinante)
    {
        ListaDoResultadoConferida lista = await ConferirAsync(
            Comando(Guid.CreateVersion7()) with { Assinante = assinante }, CalculoNaPublicacaoConferido.NaoExigidoPeloItem);

        (string?, string)[] esperadas = faltaOAssinante
            ? [(Campo, PublicacaoDoResultadoErrorCodes.ListaNaoSeAplica), ("assinante", CodigosDeValidacao.Obrigatorio)]
            : [(Campo, PublicacaoDoResultadoErrorCodes.ListaNaoSeAplica)];
        Causas(lista).Should().Equal(esperadas);
        await ExigirNenhumaLeituraAsync();
    }

    [Fact(DisplayName = "Na correção, o documento não se aplica, o assinante vem do pedido e nada é lido")]
    public async Task Conferir_Correcao_NaoSeAplica()
    {
        PublicarProdutoDoEditalCommand comando = Comando(Guid.CreateVersion7()) with
        {
            AtoCorrigidoId = Guid.CreateVersion7(),
            MotivoDaCorrecao = "Erro de digitação",
            Assinante = "Diretora Fictícia",
        };

        ConferenciaDaListaDoResultado.RecusasDaForma(comando).Select(static recusa => (recusa.Field, recusa.Error.Code)).Should().Equal(
            (Campo, PublicacaoDoResultadoErrorCodes.ListaNaoSeAplica));
        (await ConferirAsync(comando)).Should().Be(ListaDoResultadoConferida.Nenhuma);
        comando.AssinanteVemDoPedido.Should().BeTrue();
        await ExigirNenhumaLeituraAsync();
    }

    [Fact(DisplayName = "Sem documento informado nada é lido, mesmo havendo documento pronto")]
    public async Task Conferir_SemDocumentoInformado_NaoLe()
    {
        await ProntoAsync();
        PublicarProdutoDoEditalCommand comando = Comando(Guid.Empty) with { DocumentoDoResultadoId = null };

        ConferenciaDaListaDoResultado.RecusasDaForma(comando).Should().BeEmpty();
        (await ConferirAsync(comando)).Should().Be(ListaDoResultadoConferida.Nenhuma);
        comando.AssinanteVemDoPedido.Should().BeTrue();
        await ExigirNenhumaLeituraAsync();
    }

    [Fact(DisplayName = "Com o cálculo recusado, o documento não é conferido, e o assinante enviado junto com ele é recusado")]
    public async Task Conferir_CalculoRecusado_NaoLeODocumento()
    {
        CalculoNaPublicacaoConferido recusado = CalculoNaPublicacaoConferido.Recusado(new DomainError("uniplus.teste.calculo", "Recusado."));

        ListaDoResultadoConferida lista = await ConferirAsync(
            Comando(Guid.CreateVersion7()) with { Assinante = "Diretora Fictícia" }, recusado);

        Causas(lista).Should().Equal(("assinante", PublicacaoDoResultadoErrorCodes.AssinanteDefinidoNaGeracao));
        await ExigirNenhumaLeituraAsync();
    }

    private static IEnumerable<(string? Campo, string Codigo)> Causas(ListaDoResultadoConferida lista) =>
        lista.Recusas.Select(static recusa => (recusa.Field, recusa.Error.Code));

    private async Task ExigirNenhumaLeituraAsync()
    {
        await _cenario.Documentos.DidNotReceiveWithAnyArgs().ObterDeCalculoDoItemAsync(default, default!, default, default);
        await _arquivos.DidNotReceiveWithAnyArgs().ListarDoProcessoAsync(default, default!, default);
    }

    private PublicarProdutoDoEditalCommand Comando(Guid documentoId) => new(
        _cenario.Item.ProcessoSeletivoId, _cenario.Publicacao.ProdutoId, "5/2027", new DateOnly(2027, 1, 20), Assinante: null,
        DocumentoPrincipalId: Guid.CreateVersion7(), DocumentoDoResultadoId: documentoId);

    private Task<ListaDoResultadoConferida> ConferirAsync(
        PublicarProdutoDoEditalCommand comando, CalculoNaPublicacaoConferido? calculo = null, DateTimeOffset? instante = null)
    {
        ConferenciaDaListaDoResultado conferencia = new(_cenario.Documentos,
            new ConferenciaDoDocumentoNaPublicacao(new(Substitute.For<ILeituraNoMesmoInstante>(), new(_cenario.Origem()))), _arquivos);
        EstadoDoPedidoConferido estado = new(null!, new InstanteDoComando(instante ?? NaPublicacao, new DateOnly(2027, 1, 20)));
        PedidoDoAtoConferido pedido = new(comando,
            PedidoDoAtoDoProcesso.De(comando, ConferenciaDaListaDoResultado.RecusasDaForma(comando)), estado, [], ResultadoDosDocumentos.NaoLido);
        return conferencia.ConferirAsync(
            comando, pedido, calculo ?? new([], new(_cenario.Calculo.Id, _cenario.Item)), CancellationToken.None);
    }

    /// <summary>O documento em geração, pedido pelo caminho real, com o resumo dos dados e os assinantes do momento do pedido.</summary>
    private async Task<DocumentoDoResultado> PedidoAsync()
    {
        DocumentoDoResultado? pedido = null;
        _cenario.Documentos.When(static documentos => documentos.Adicionar(Arg.Any<DocumentoDoResultado>()))
            .Do(chamada => pedido = chamada.Arg<DocumentoDoResultado>());
        (Result<Guid> resposta, _) = await _cenario.PedirAsync();
        resposta.IsSuccess.Should().BeTrue(resposta.Error?.Message);
        _cenario.Documentos.ObterDeCalculoDoItemAsync(
            _cenario.Item.ProcessoSeletivoId, _cenario.Item.ItemDoEdital, pedido!.Id, Arg.Any<CancellationToken>()).Returns(pedido);
        return pedido;
    }

    private async Task<DocumentoDoResultado> ProntoAsync()
    {
        DocumentoDoResultado documento = await PedidoAsync();
        Concluir(documento).Should().BeTrue();
        return documento;
    }

    private bool Concluir(DocumentoDoResultado documento) => documento.Concluir(
        [
            Arquivo(documento, AnexoDoResultado.ListaDeEspera, "Anexo II", FormatoDeDocumento.Ods),
            Arquivo(documento, AnexoDoResultado.Classificacao, "Anexo I", FormatoDeDocumento.Pdf),
            Arquivo(documento, AnexoDoResultado.ListaDeEspera, "Anexo II", FormatoDeDocumento.Pdf),
            Arquivo(documento, AnexoDoResultado.Classificacao, "Anexo I", FormatoDeDocumento.Ods),
        ], CenarioDoCalculoNaPublicacao.Encerradas.AddMinutes(1));

    private ArquivoGerado Arquivo(DocumentoDoResultado documento, AnexoDoResultado anexo, string nome, FormatoDeDocumento formato)
    {
        DocumentoAPublicar registro = DocumentoAPublicar.IniciarGerado(
            documento.ProcessoSeletivoId, $"Resultado preliminar – {nome}", formato, documento.PrazoAte);
        registro.RegistrarGerado(2048, new string('d', 64), CenarioDoCalculoNaPublicacao.Encerradas.AddMinutes(1));
        _gravados.Add(registro);
        return new(anexo, 1, 1, registro, []);
    }
}
