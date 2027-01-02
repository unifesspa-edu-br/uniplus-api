namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.AtosDoProcesso;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ArquivosDoResultadoNaPublicacaoTests
{
    private readonly CenarioDaPublicacaoDoProdutoDoEdital _publicacao = new();
    private readonly CenarioDaGeracaoDoDocumento _geracao = new();

    [Theory(DisplayName = "O documento sem arquivos assinados é recusado")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DocumentoSemAssinados_Recusa(bool vazio)
    {
        await PrepararAsync();
        ListaDoResultadoConferida lista = await ConferirAsync(vazio ? [] : null);
        Causas(lista).Should().Equal(("documentoDoResultadoId", PublicacaoDoResultadoErrorCodes.SemArquivoAssinado));
    }

    [Fact(DisplayName = "Os assinados precedem as planilhas na ordem das partes e usam os nomes gerados")]
    public async Task ParesValidos_AnexosNaOrdem()
    {
        await PrepararAsync();
        ArquivoAssinadoDoAto[] pares = Assinar();
        ListaDoResultadoConferida lista = await ConferirAsync([.. pares.Reverse()]);
        lista.Recusas.Should().BeEmpty();
        lista.Anexos.Take(2).Select(static anexo => anexo.Documento.Id).Should().Equal(pares.Select(static par => par.AssinadoId));
        lista.Anexos.Select(static anexo => anexo.Nome).Should().Equal("classificacao.pdf", "lista-de-espera.pdf", "classificacao.ods", "lista-de-espera.ods");
    }

    [Fact(DisplayName = "As posições repetidas, o par inválido e o assinado substituído são recusados na ordem")]
    public async Task ParesInvalidos_RecusasNaOrdem()
    {
        await PrepararAsync();
        ArquivoAssinadoDoAto[] pares = Assinar();
        ListaDoResultadoConferida lista = await ConferirAsync([pares[0], new(Guid.NewGuid(), Guid.NewGuid()), pares[0], pares[1] with { AssinadoId = Guid.NewGuid() }]);
        Causas(lista).Should().Equal(
            ("arquivosAssinados[0].arquivoId", PublicacaoDoResultadoErrorCodes.ArquivoInformadoInvalido),
            ("arquivosAssinados[1].arquivoId", PublicacaoDoResultadoErrorCodes.ArquivoInformadoInvalido),
            ("arquivosAssinados[2].arquivoId", PublicacaoDoResultadoErrorCodes.ArquivoInformadoInvalido),
            ("arquivosAssinados[3].assinadoId", PublicacaoDoResultadoErrorCodes.ArquivoAssinadoSubstituido));
    }

    [Fact(DisplayName = "A planilha informada como PDF é recusada junto com a falta das partes")]
    public async Task ParInvalidoEFaltas_RecusasJuntas()
    {
        await PrepararAsync();
        Guid planilha = _geracao.Documento.Arquivos.First(static arquivo => arquivo.Formato == FormatoDeDocumento.Ods).Id;
        ListaDoResultadoConferida lista = await ConferirAsync([new(planilha, Guid.NewGuid())]);
        Causas(lista).Should().Equal(
            ("arquivosAssinados[0].arquivoId", PublicacaoDoResultadoErrorCodes.ArquivoInformadoInvalido),
            ("documentoDoResultadoId", PublicacaoDoResultadoErrorCodes.SemArquivoAssinado));
    }

    [Theory(DisplayName = "Os PDFs assinados e as planilhas contam no limite de anexos")]
    [InlineData(18, false)]
    [InlineData(19, true)]
    public async Task LimiteDeAnexos_ConsideraArquivosDoResultado(int quantidade, bool excede)
    {
        await PrepararAsync();
        ListaDoResultadoConferida lista = await ConferirAsync(Assinar(), quantidade);
        (string?, string)[] esperadas = excede ? [("anexos", AtoDoProcessoErrorCodes.QuantidadeDeAnexosExcedida)] : [];
        Causas(lista).Should().Equal(esperadas);
    }

    [Fact(DisplayName = "A falta de assinados, o limite e o nome repetido saem juntos na ordem")]
    public async Task RecusasIndependentes_SaemJuntas()
    {
        await PrepararAsync();
        ListaDoResultadoConferida lista = await ConferirAsync(null, 19, "classificacao.pdf");
        Causas(lista).Should().Equal(
            ("documentoDoResultadoId", PublicacaoDoResultadoErrorCodes.SemArquivoAssinado),
            ("anexos", AtoDoProcessoErrorCodes.QuantidadeDeAnexosExcedida),
            ("anexos[0].nome", AtoDoProcessoErrorCodes.AnexoNomeRepetido));
    }

    [Theory(DisplayName = "O arquivo do documento que foi apagado recusa a publicação da classificação")]
    [InlineData(FormatoDeDocumento.Pdf)]
    [InlineData(FormatoDeDocumento.Ods)]
    public async Task ArquivoApagado_Recusa(FormatoDeDocumento formato)
    {
        await PrepararAsync();
        ArquivoAssinadoDoAto[] pares = Assinar();
        Guid apagado = _geracao.Registrados.First(arquivo => arquivo.Formato == formato).Id;
        DocumentoAPublicar[] restantes = [.. _geracao.Registrados.Where(arquivo => arquivo.Id != apagado)];
        _publicacao.Documentos.ListarDoProcessoAsync(Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(restantes);

        ListaDoResultadoConferida lista = await ConferirAsync(pares);

        Causas(lista).Should().Equal(("documentoDoResultadoId", PublicacaoDoResultadoErrorCodes.ArquivoApagado));
        lista.Anexos.Should().BeEmpty();
    }

    private static IEnumerable<(string? Campo, string Codigo)> Causas(ListaDoResultadoConferida lista) =>
        lista.Recusas.Select(static recusa => (recusa.Field, recusa.Error.Code));

    private async Task PrepararAsync()
    {
        await _geracao.GerarAsync();
        DocumentoDoResultado documento = _geracao.Documento;
        _publicacao.DocumentosDoResultado.ObterDeCalculoDoItemAsync(documento.ProcessoSeletivoId, documento.ItemDoEdital,
            documento.Id, Arg.Any<CancellationToken>()).Returns(documento);
        _publicacao.Documentos.ListarDoProcessoAsync(Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(_ => _geracao.Registrados);
    }

    private ArquivoAssinadoDoAto[] Assinar()
    {
        DocumentoAPublicar[] assinados = [.. _geracao.Registrados.Where(static arquivo => arquivo.Formato == FormatoDeDocumento.Pdf).Select(AssinarArquivo)];
        _publicacao.Documentos.ListarAssinadosDosArquivosAsync(Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns(assinados);
        return [.. _geracao.Documento.Arquivos.Where(static arquivo => arquivo.Formato == FormatoDeDocumento.Pdf)
            .Select(arquivo => new ArquivoAssinadoDoAto(arquivo.Id, assinados.Single(a => a.ArquivoGeradoId == arquivo.DocumentoAPublicarId).Id))];
    }

    private DocumentoAPublicar AssinarArquivo(DocumentoAPublicar gerado)
    {
        DocumentoAPublicar assinado = DocumentoAPublicar.IniciarAssinado(gerado, _geracao.Relogio, TimeSpan.FromMinutes(15));
        assinado.EnviarParaVerificacao("\"ficticio\"").IsSuccess.Should().BeTrue();
        assinado.RegistrarVerificado(2048, new string('e', 64), _geracao.Relogio.GetUtcNow(), assinado.ChaveDefinitivaPrevista, true).Should().BeTrue();
        return assinado;
    }

    private Task<ListaDoResultadoConferida> ConferirAsync(IReadOnlyList<ArquivoAssinadoDoAto>? pares, int quantidade = 0, string? nome = null)
    {
        DocumentoDoResultado documento = _geracao.Documento;
        OcorrenciaDoItemDoEdital item = OcorrenciaDoItemDoEdital.Criar(documento.ProcessoSeletivoId, documento.ItemDoEdital, documento.CicloDoItem);
        PublicarProdutoDoEditalCommand comando = new(documento.ProcessoSeletivoId, Guid.NewGuid(), null, null, null, null,
            Anexos: [.. Enumerable.Range(0, quantidade).Select(static n => new AnexoSolicitadoDoAto(Guid.NewGuid(), $"Anexo {n}"))],
            DocumentoDoResultadoId: documento.Id, ArquivosAssinados: pares);
        EstadoDoPedidoConferido estado = new(null!, new InstanteDoComando(_geracao.Relogio.GetUtcNow(), new DateOnly(2027, 1, 22)));
        ResultadoDosDocumentos enviados = new([], null) { NomesDosAnexos = nome is null ? [] : [("anexos[0].nome", nome)] };
        PedidoDoAtoConferido pedido = new(comando, PedidoDoAtoDoProcesso.De(comando, []), estado, [], enviados);
        ConferenciaDosDadosDoDocumento dados = new(_geracao.Gravacao, new(_geracao.Origem, _geracao.Origem));
        ConferenciaDaListaDoResultado conferencia = new(_publicacao.DocumentosDoResultado, new(dados, _publicacao.Documentos), new(_publicacao.Documentos));
        return conferencia.ConferirAsync(comando, pedido, new([], new(((CalculoDeOrigem)documento.Origem).CalculoId, item)), CancellationToken.None);
    }
}
