namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Publicacoes.Contracts;
using Unifesspa.UniPlus.Selecao.Application.Commands.AtosDoProcesso;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.CenarioDaPublicacaoDoProdutoDoEdital;

public sealed class PublicacaoComDocumentoDoResultadoTests
{
    private const string Obrigatorio = "uniplus.validacao.obrigatorio";
    private const string Campo = "documentoDoResultadoId";

    private readonly CenarioDaPublicacaoDoProdutoDoEdital _cenario = new();
    private readonly ProdutoDaFase _preliminar;

    public PublicacaoComDocumentoDoResultadoTests() => (_preliminar, _) = _cenario.ParNaMesmaFase();

    [Fact]
    public async Task Publicar_Preliminar_GravaPapelNaDivulgacao()
    {
        AtoDoProcesso? gravado = null;
        await _cenario.Atos.AdicionarAsync(Arg.Do<AtoDoProcesso>(ato => gravado = ato), Arg.Any<CancellationToken>());
        (Result<AtoPublicadoDto> resposta, _) = await _cenario.Publicar(_cenario.Comando(_preliminar.Id));
        resposta.IsSuccess.Should().BeTrue(resposta.Error?.Message);
        gravado.Should().NotBeNull();
        _cenario.Divulgacao.AtosDivulgados.Single(ato => ato.AtoId == gravado!.Id)
            .PapelDaPublicacao.Should().Be(PapelDaPublicacaoPrevista.Preliminar);
    }

    [Fact(DisplayName = "Sem documento do resultado, o ato leva o assinante e os anexos do pedido, e nenhum documento é lido")]
    public async Task SemDocumento_UsaOPedido()
    {
        AtoDoProcesso? gravado = null;
        await _cenario.Atos.AdicionarAsync(Arg.Do<AtoDoProcesso>(a => gravado = a), Arg.Any<CancellationToken>());

        (Result<AtoPublicadoDto> resposta, _) = await _cenario.Publicar(_cenario.Comando(_preliminar.Id));

        resposta.IsSuccess.Should().BeTrue(resposta.Error?.Message);
        gravado!.Assinante.Should().Be("Diretor do CEPS");
        gravado.Anexos.Should().BeEmpty();
        await ExigirQueNenhumDocumentoFoiLidoAsync();
    }

    [Theory(DisplayName = "No item que não exige cálculo, publicado ou não, a recusa do documento sai junto de todas as outras causas")]
    [InlineData(null, false)]
    [InlineData("Diretora Fictícia", false)]
    [InlineData(null, true)]
    [InlineData("Diretora Fictícia", true)]
    public async Task ItemSemCalculo_SequenciaInteira(string? assinante, bool jaPublicado)
    {
        if (jaPublicado) _cenario.Publicado(Materia, _preliminar.Id);

        IReadOnlyList<FieldError> recusas = await _cenario.Recusas(
            ComTudoRecusado(_cenario.Comando(_preliminar.Id, politica: false), assinante));

        recusas.Select(static r => (r.Field, r.Error.Code)).Should().Equal(SemCalculo(assinante, jaPublicado));
        await ExigirQueNenhumDocumentoFoiLidoAsync();
    }

    [Fact(DisplayName = "Sem o documento informado, o item já publicado mantém o assinante na forma e a recusa do item depois dela")]
    public async Task ItemRecusadoSemDocumento_SequenciaInteira()
    {
        _cenario.Publicado(Materia, _preliminar.Id);

        IReadOnlyList<FieldError> recusas = await _cenario.Recusas(
            ComTudoRecusado(_cenario.Comando(_preliminar.Id, politica: false), assinante: null) with { DocumentoDoResultadoId = null });

        recusas.Select(static r => (r.Field, r.Error.Code)).Should().Equal(
            ("dataDoAto", Obrigatorio),
            ("assinante", Obrigatorio),
            (null, AtoDoProcessoErrorCodes.ProdutoJaPublicado),
            ("documentoPrincipalId", AtoDoProcessoErrorCodes.DocumentoNaoEncontrado),
            ("politicaDeDivulgacaoConfirmada", AtoDoProcessoErrorCodes.PoliticaDeDivulgacaoNaoConfirmada));
        await ExigirQueNenhumDocumentoFoiLidoAsync();
    }

    [Fact(DisplayName = "O motivo da correção sem o ato corrigido é recusado na forma, e o documento informado não é conferido")]
    public async Task MotivoSemAtoCorrigido_NaoConfereODocumento()
    {
        IReadOnlyList<FieldError> recusas = await _cenario.Recusas(
            ComTudoRecusado(_cenario.Comando(_preliminar.Id, politica: false), assinante: null) with
            {
                DataDoAto = DataDoAto,
                MotivoDaCorrecao = "Erro de digitação",
            });

        recusas.Select(static r => (r.Field, r.Error.Code)).Should().Equal(
            (AtoDoProcesso.CampoDoAtoCorrigido, AtoDoProcessoErrorCodes.AtoCorrigidoObrigatorio),
            ("documentoPrincipalId", AtoDoProcessoErrorCodes.DocumentoNaoEncontrado),
            ("politicaDeDivulgacaoConfirmada", AtoDoProcessoErrorCodes.PoliticaDeDivulgacaoNaoConfirmada));
        await ExigirQueNenhumDocumentoFoiLidoAsync();
    }

    [Fact(DisplayName = "Na correção, a recusa do documento sai antes das demais causas, e o assinante continua obrigatório")]
    public async Task Correcao_SequenciaInteira()
    {
        AtoDoProcesso original = _cenario.Publicado(Materia, _preliminar.Id);

        IReadOnlyList<FieldError> recusas = await _cenario.Recusas(
            ComTudoRecusado(_cenario.Comando(_preliminar.Id, politica: false, corrige: original.Id), assinante: null));

        recusas.Select(static r => (r.Field, r.Error.Code)).Should().Equal(
            (Campo, PublicacaoDoResultadoErrorCodes.ListaNaoSeAplica),
            ("dataDoAto", Obrigatorio),
            ("assinante", Obrigatorio),
            ("documentoPrincipalId", AtoDoProcessoErrorCodes.DocumentoNaoEncontrado),
            ("politicaDeDivulgacaoConfirmada", AtoDoProcessoErrorCodes.PoliticaDeDivulgacaoNaoConfirmada));
        await ExigirQueNenhumDocumentoFoiLidoAsync();
    }

    [Fact(DisplayName = "Arquivos assinados sem documento são recusados")]
    public async Task AssinadosSemDocumento_Recusa()
    {
        PublicarProdutoDoEditalCommand comando = _cenario.Comando(_preliminar.Id) with { ArquivosAssinados = [] };
        PedidoDoAtoConferido pedido = new(comando, PedidoDoAtoDoProcesso.De(comando, []), null, [], ResultadoDosDocumentos.NaoLido);
        ConferenciaDaListaDoResultado conferencia = new(_cenario.DocumentosDoResultado, null!, new(_cenario.Documentos));
        ListaDoResultadoConferida lista = await conferencia.ConferirAsync(comando, pedido, CalculoNaPublicacaoConferido.SemCalculo, CancellationToken.None);
        lista.Recusas.Select(static recusa => (recusa.Field, recusa.Error.Code)).Should().Equal(
            (Campo, PublicacaoDoResultadoErrorCodes.DocumentoNaoGerado));
        await ExigirQueNenhumDocumentoFoiLidoAsync();
    }

    [Fact(DisplayName = "Arquivos assinados não se aplicam ao item que não exige cálculo")]
    public async Task AssinadosNoItemSemCalculo_Recusa()
    {
        PublicarProdutoDoEditalCommand comando = _cenario.Comando(_preliminar.Id) with { ArquivosAssinados = [] };
        IReadOnlyList<FieldError> recusas = await _cenario.Recusas(comando);
        recusas.Select(static recusa => (recusa.Field, recusa.Error.Code)).Should().Equal(
            ("arquivosAssinados", PublicacaoDoResultadoErrorCodes.ListaNaoSeAplica));
        await ExigirQueNenhumDocumentoFoiLidoAsync();
    }

    [Fact(DisplayName = "Arquivos assinados não se aplicam à correção de um ato")]
    public async Task AssinadosNaCorrecao_Recusa()
    {
        AtoDoProcesso original = _cenario.Publicado(Materia, _preliminar.Id);
        PublicarProdutoDoEditalCommand comando = _cenario.Comando(_preliminar.Id, corrige: original.Id) with { ArquivosAssinados = [] };
        IReadOnlyList<FieldError> recusas = await _cenario.Recusas(comando);
        recusas.Select(static recusa => (recusa.Field, recusa.Error.Code)).Should().Equal(
            ("arquivosAssinados", PublicacaoDoResultadoErrorCodes.ListaNaoSeAplica));
        await ExigirQueNenhumDocumentoFoiLidoAsync();
    }

    [Fact(DisplayName = "Com o documento aceito, as planilhas entram depois dos anexos enviados, e o ato leva os nomes gravados nele")]
    public async Task DocumentoAceito_AnexosEAssinantes()
    {
        DocumentoAPublicar enviado = Documento(_cenario.FaseDoItem.FaseId);
        _cenario.NoProcesso(_cenario.Principal, enviado);
        AnexoConferido[] planilhas = [Planilha("Anexo I", 'd'), Planilha("Anexo II", 'e')];

        (AtoDoProcesso gravado, AtoNormativoPublicado entregue) = await PublicarComAsync(enviado, new([], planilhas, "Pessoa Fictícia Um; Pessoa Fictícia Dois"));

        Guid[] naOrdem = [enviado.Id, planilhas[0].Documento.Id, planilhas[1].Documento.Id];
        gravado.Assinante.Should().Be("Pessoa Fictícia Um; Pessoa Fictícia Dois");
        gravado.Anexos.OrderBy(static a => a.Ordem).Select(static a => a.DocumentoAPublicarId).Should().Equal(naOrdem);
        entregue.Assinante.Should().Be(gravado.Assinante);
        entregue.Anexos.Select(static a => (a.Nome, a.Hash)).Should().Equal(
            ("Edital complementar.pdf", enviado.HashSha256!),
            ("Resultado preliminar – Anexo I.ods", new string('d', 64)),
            ("Resultado preliminar – Anexo II.ods", new string('e', 64)));
    }

    /// <summary>Todas as recusas do pedido sem nada em ordem, num item que não exige cálculo, na ordem da resposta.</summary>
    private static (string?, string)[] SemCalculo(string? assinante, bool jaPublicado)
    {
        (string?, string)[] doItem = jaPublicado ? [(null, AtoDoProcessoErrorCodes.ProdutoJaPublicado)] : [];
        (string?, string)[] doAssinante = assinante is null ? [("assinante", Obrigatorio)] : [];
        return
        [
            ("dataDoAto", Obrigatorio),
            .. doItem,
            (Campo, PublicacaoDoResultadoErrorCodes.ListaNaoSeAplica),
            .. doAssinante,
            ("documentoPrincipalId", AtoDoProcessoErrorCodes.DocumentoNaoEncontrado),
            ("politicaDeDivulgacaoConfirmada", AtoDoProcessoErrorCodes.PoliticaDeDivulgacaoNaoConfirmada),
        ];
    }

    private static PublicarProdutoDoEditalCommand ComTudoRecusado(PublicarProdutoDoEditalCommand comando, string? assinante) => comando with
    {
        DataDoAto = null,
        Assinante = assinante,
        DocumentoPrincipalId = Guid.CreateVersion7(),
        DocumentoDoResultadoId = Guid.CreateVersion7(),
    };

    /// <summary>Publica o ato preparado do pedido, com um anexo enviado, acrescido do que o documento aceito traz.</summary>
    /// <returns>O ato gravado e o ato entregue ao registro central.</returns>
    private async Task<(AtoDoProcesso Gravado, AtoNormativoPublicado Entregue)> PublicarComAsync(
        DocumentoAPublicar enviado, ListaDoResultadoConferida documentoAceito)
    {
        AtoDoProcesso? gravado = null;
        AtoNormativoPublicado? entregue = null;
        await _cenario.Atos.AdicionarAsync(Arg.Do<AtoDoProcesso>(a => gravado = a), Arg.Any<CancellationToken>());
        _ = _cenario.Registro.RegistrarAsync(Arg.Do<AtoNormativoPublicado>(a => entregue = a), Arg.Any<CancellationToken>());
        PublicarProdutoDoEditalCommand comando = _cenario.Comando(_preliminar.Id) with { Anexos = [new(enviado.Id, "Edital complementar")] };
        AtoAPublicar doPedido = (await _cenario.Preparacao().PrepararAsync(comando, _cenario.FaseDoItem.FaseId, CancellationToken.None)).Value!;
        (await _cenario.Publicacao().PublicarAsync(documentoAceito.Em(doPedido), CancellationToken.None)).Resposta.IsSuccess.Should().BeTrue();
        return (gravado!, entregue!);
    }

    private AnexoConferido Planilha(string anexo, char soma)
    {
        DocumentoAPublicar documento = DocumentoAPublicar.IniciarGerado(
            _cenario.ProcessoId, $"Resultado preliminar – {anexo}", FormatoDeDocumento.Ods, Agora.AddDays(30));
        documento.RegistrarGerado(2048, new string(soma, 64), Agora);
        return new(documento, documento.NomeArquivo);
    }

    private Task<DocumentoDoResultado?> ExigirQueNenhumDocumentoFoiLidoAsync() =>
        _cenario.DocumentosDoResultado.DidNotReceiveWithAnyArgs().ObterDeCalculoDoItemAsync(default, default!, default, default);
}
