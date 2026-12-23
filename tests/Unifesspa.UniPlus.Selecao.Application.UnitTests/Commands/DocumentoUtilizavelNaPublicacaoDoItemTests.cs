namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.AtosDoProcesso;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// O item da fase só sai com o arquivo enviado para a fase ou, para quem também publica o processo na unidade dona, com o
/// arquivo dela. O arquivo que não pode ser usado recebe a recusa do inexistente, junto das demais recusas do pedido.
/// </summary>
public sealed class DocumentoUtilizavelNaPublicacaoDoItemTests
{
    private readonly CenarioDaPublicacaoDoProdutoDoEdital _cenario = new();

    [Fact(DisplayName = "O arquivo enviado para a fase do item é aceito sem consultar a permissão na unidade dona")]
    public async Task ArquivoDaFase_Publica()
    {
        (ProdutoDaFase preliminar, _) = _cenario.ParNaMesmaFase();

        (await _cenario.Publicar(_cenario.Comando(preliminar.Id))).Resposta.IsSuccess.Should().BeTrue();

        await _cenario.Donos.DidNotReceiveWithAnyArgs().DoProcessoAsync(default, default);
        await _cenario.Verificador.DidNotReceive().ExigirAsync(
            PermissaoSelecao.ProcessosPublicar.Requisito, Arg.Any<ResourceContext?>(), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "O arquivo da unidade dona é aceito de quem também publica o processo nela")]
    public async Task ArquivoDaDona_ComPermissaoNela_Publica()
    {
        (ProdutoDaFase preliminar, _) = _cenario.ParNaMesmaFase();
        DocumentoAPublicar daDona = NoProcesso(CenarioDaPublicacaoDoProdutoDoEdital.Documento(faseId: null));
        NaDona(ResultadoDoAcesso.Permitido);

        (Result<AtoPublicadoDto> resposta, _) =
            await _cenario.Publicar(_cenario.Comando(preliminar.Id) with { DocumentoPrincipalId = daDona.Id });

        resposta.IsSuccess.Should().BeTrue();
    }

    [Fact(DisplayName = "O arquivo da unidade dona sem permissão nela e o de outra fase têm a mesma recusa do arquivo inexistente")]
    public async Task ArquivoQueNaoPodeSerUsado_RecusaComoInexistente()
    {
        (ProdutoDaFase preliminar, _) = _cenario.ParNaMesmaFase();
        DocumentoAPublicar[] alheios =
            [CenarioDaPublicacaoDoProdutoDoEdital.Documento(faseId: null), CenarioDaPublicacaoDoProdutoDoEdital.Documento(Guid.CreateVersion7())];
        NoProcesso(alheios);
        NaDona(ResultadoDoAcesso.Negado);

        FieldError inexistente = (await RecusasAsync(preliminar, Guid.CreateVersion7())).Should().ContainSingle().Subject;

        inexistente.Error.Code.Should().Be(AtoDoProcessoErrorCodes.DocumentoNaoEncontrado);
        foreach (DocumentoAPublicar alheio in alheios)
        {
            (await RecusasAsync(preliminar, alheio.Id)).Should().Equal(inexistente);
        }
    }

    [Fact(DisplayName = "O pedido com tudo errado recusa de uma vez o arquivo que não pode ser usado, o formato do principal, o nome de outro anexo e o assinante")]
    public async Task PedidoComTudoErrado_RecusaTudoJunto()
    {
        (ProdutoDaFase preliminar, _) = _cenario.ParNaMesmaFase();

        IReadOnlyList<FieldError> recusas = await _cenario.Recusas(ComTudoErrado(preliminar));

        recusas.Select(static r => r.Field).Should().BeEquivalentTo(
            "assinante", "documentoPrincipalId", "anexos[0].documentoId", "anexos[1].nome");
        recusas.Single(static r => r.Field == "anexos[0].documentoId").Error.Code.Should().Be(AtoDoProcessoErrorCodes.DocumentoNaoEncontrado);
    }

    private PublicarProdutoDoEditalCommand ComTudoErrado(ProdutoDaFase item)
    {
        DocumentoAPublicar principalEmDocx = CenarioDaPublicacaoDoProdutoDoEdital.Documento(_cenario.FaseDoItem.FaseId, TiposDeMidiaDeArquivo.Docx);
        DocumentoAPublicar deOutraFase = CenarioDaPublicacaoDoProdutoDoEdital.Documento(Guid.CreateVersion7());
        DocumentoAPublicar daFase = CenarioDaPublicacaoDoProdutoDoEdital.Documento(_cenario.FaseDoItem.FaseId);
        NoProcesso(principalEmDocx, deOutraFase, daFase);

        return _cenario.Comando(item.Id) with
        {
            Assinante = null,
            DocumentoPrincipalId = principalEmDocx.Id,
            Anexos = [new AnexoSolicitadoDoAto(deOutraFase.Id, "Lista"), new AnexoSolicitadoDoAto(daFase.Id, "a/b")],
        };
    }

    private Task<IReadOnlyList<FieldError>> RecusasAsync(ProdutoDaFase item, Guid documentoId) =>
        _cenario.Recusas(_cenario.Comando(item.Id) with { DocumentoPrincipalId = documentoId });

    private DocumentoAPublicar NoProcesso(params DocumentoAPublicar[] documentos)
    {
        _cenario.Documentos.ListarDoProcessoAsync(_cenario.ProcessoId, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(call => documentos.Where(d => call.ArgAt<IReadOnlyCollection<Guid>>(1).Contains(d.Id)).ToList());
        return documentos[0];
    }

    private void NaDona(ResultadoDoAcesso acesso)
    {
        _cenario.Donos.DoProcessoAsync(_cenario.ProcessoId, Arg.Any<CancellationToken>()).Returns(UnidadesDeTeste.Cga.OrigemId);
        _cenario.Verificador.ExigirAsync(PermissaoSelecao.ProcessosPublicar.Requisito, Arg.Any<ResourceContext?>(), Arg.Any<CancellationToken>()).Returns(acesso);
    }
}
