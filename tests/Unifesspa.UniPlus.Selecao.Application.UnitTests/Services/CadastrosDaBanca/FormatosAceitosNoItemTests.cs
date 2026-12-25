namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.CadastrosDaBanca;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class FormatosAceitosNoItemTests
{
    private readonly CenarioDosDocumentosDoCadastro _cenario = new();

    [Theory(DisplayName = "O item, mesmo não entregue, traz os formatos a que a exigência restringe o documento")]
    [InlineData("JPEG,PNG")]
    [InlineData("PDF")]
    [InlineData("PDF,JPEG,PNG")]
    public async Task ExigenciaComRestricao_TrazOsCodigosDosFormatos(string formatos)
    {
        ArgumentNullException.ThrowIfNull(formatos);
        string[] codigos = formatos.Split(',');
        CadastroALer cadastro = await _cenario.ConvocarAsync(Publicar(Aceitando(codigos)));

        ItemDoCadastroDto item = await ItemAsync(cadastro);

        item.Situacao.Codigo.Should().Be("NAO_ENTREGUE");
        item.FormatosAceitos.Should().Equal(codigos);
    }

    [Fact(DisplayName = "O item da exigência que aceita qualquer formato traz a lista vazia")]
    public async Task ExigenciaSemRestricao_TrazListaVazia()
    {
        CadastroALer cadastro = await _cenario.ConvocarAsync(Publicar(FormatosPermitidos.Criar(true, null).Value!));

        (await ItemAsync(cadastro)).FormatosAceitos.Should().BeEmpty();
    }

    [Fact(DisplayName = "Os formatos são os da versão publicada que rege o cadastro, não os de uma versão publicada depois")]
    public async Task VersaoPublicadaDepois_NaoMudaOsFormatosDoCadastro()
    {
        Guid daChamada = Publicar(Aceitando("JPEG"));
        Publicar(Aceitando("PDF"));
        CadastroALer cadastro = await _cenario.ConvocarAsync(daChamada);

        (await ItemAsync(cadastro)).FormatosAceitos.Should().Equal("JPEG");
    }

    private static FormatosPermitidos Aceitando(params string[] codigos) =>
        FormatosPermitidos.Criar(false, [.. codigos.Select(static codigo => (codigo, (int?)null))]).Value!;

    private Guid Publicar(FormatosPermitidos formatos)
    {
        DocumentoExigido exigencia = DocumentoExigidoDeTeste.Novo().NaEtapa(_cenario.Etapa.Id)
            .ComProtecao(ProtecaoDoDocumentoDeTeste.De(ClassificacaoDeProtecao.Pessoal)).ComFormatos(formatos).Criar().Value!;
        return _cenario.Processo.Publicar([_cenario.Etapa], RegraDeComprovacao.CriarRegraDeDocumento(exigencia, 0).Value!);
    }

    private async Task<ItemDoCadastroDto> ItemAsync(CadastroALer cadastro) =>
        (await _cenario.ListarItensAsync(cadastro)).Itens.Should().ContainSingle().Subject;
}
