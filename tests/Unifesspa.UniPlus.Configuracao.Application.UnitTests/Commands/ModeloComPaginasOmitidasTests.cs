namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;

using static Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands.CenarioDoHandlerDoModelo;

public sealed class ModeloComPaginasOmitidasTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Gravar_PaginasOmitidasEItemSemRotulo_DevolveTodasAsRecusas(bool atualizar)
    {
        CenarioDoHandlerDoModelo cenario = new();
        ConteudoDoModeloInput conteudo = ComComposicao(Campo("DECLARA_IRPF_MEMBRO_FAMILIA", 0)) with
        {
            Paginas = null,
            Itens = [ItemSemRotulo("CERTIFICADO", 0)],
        };
        IReadOnlyList<FieldError> recusas = atualizar
            ? (await cenario.AtualizarAsync(Existente(null), conteudo, null)).Errors
            : (await cenario.CriarAsync(conteudo)).Errors;
        recusas.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("conteudo.paginas", CodigosDeValidacao.Obrigatorio),
            ("conteudo.itens[0].apresentacao.rotulo", "ItemFormulario.RotuloObrigatorio"));
        await cenario.UnitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Gravar_SomentePaginasOmitidas_RecusaListaObrigatoria(bool atualizar)
    {
        CenarioDoHandlerDoModelo cenario = new();
        ConteudoDoModeloInput conteudo = Conteudo(Item("CERTIFICADO", 0)) with { Paginas = null };
        IReadOnlyList<FieldError> recusas = atualizar
            ? (await cenario.AtualizarAsync(Existente(null), conteudo, null)).Errors
            : (await cenario.CriarAsync(conteudo)).Errors;
        recusas.Select(static e => (e.Field, e.Error.Code)).Should().Equal(("conteudo.paginas", CodigosDeValidacao.Obrigatorio));
        await cenario.UnitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Gravar_ListaDePaginasVazia_ConfereBloco(bool atualizar)
    {
        CenarioDoHandlerDoModelo cenario = new();
        ConteudoDoModeloInput conteudo = Conteudo() with { Paginas = [] };
        IReadOnlyList<FieldError> recusas = atualizar
            ? (await cenario.AtualizarAsync(Existente(null), conteudo, null)).Errors
            : (await cenario.CriarAsync(conteudo)).Errors;
        recusas.Select(static e => (e.Field, e.Error.Code)).Should().Equal(("conteudo.paginas", EstruturaFormularioErrorCodes.BlocoExigidoAusente));
        await cenario.UnitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }
}
