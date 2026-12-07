namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.CenarioDaAplicacaoDoModeloDeFormulario;

public sealed class AplicacaoDoModeloRecusasDaCopiaTests
{
    [Fact]
    public async Task Aplicar_CitacaoEOrdemRepetida_DevolveAmbas()
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = new();
        DadoColetadoInput citado = ItemQueCita(Item("CERTIFICADO", 0), "QUILOMBOLA", "IGUAL", true);
        Result<AplicacaoDeModeloDto> resultado = await cenario.AplicarAsync(Modelo(PapelDoFormularioDeTeste.Inscricao, [citado, Item("QUILOMBOLA", 0)]));
        resultado.Errors.Select(static e => (e.Error.Code, e.Field)).Should().Equal(
            (GrafoFormularioErrorCodes.OrdemDuplicada, null), (GrafoFormularioErrorCodes.CitaDadoPosterior, null));
    }

    [Fact]
    public async Task Aplicar_CitacaoEItemForaDeSecao_DevolveAmbas()
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = new();
        DadoColetadoInput item = ItemQueCita(Item("CERTIFICADO", 0), "QUILOMBOLA", "IGUAL", true) with { PaginaCodigo = "INEXISTENTE" };
        Result<AplicacaoDeModeloDto> resultado = await cenario.AplicarAsync(Modelo(PapelDoFormularioDeTeste.Inscricao, [item]));
        resultado.Errors.Select(static e => (e.Error.Code, e.Field)).Should().Equal(
            (EstruturaFormularioErrorCodes.ItemForaDeSecao, "modelo.itens[0].paginaCodigo"), (GrafoFormularioErrorCodes.CitaDadoNaoConhecido, null));
    }

    [Fact]
    public async Task Aplicar_CitacaoECodigoDeOutroFormulario_DevolveAmbas()
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = new();
        cenario.Catalogo.Add(Declarado("AUSENTE"));
        GrupoColetadoInput grupo = Composicao(Campo("DECLARA_IRPF_MEMBRO_FAMILIA", 0));
        (await cenario.AplicarAsync(PapelDoFormularioDeTeste.Habilitacao, Modelo(PapelDoFormularioDeTeste.Habilitacao, [], grupos: [grupo]))).IsSuccess.Should().BeTrue();
        DadoColetadoInput item = ItemQueCita(Item("CERTIFICADO", 2), "AUSENTE", "IGUAL", true);
        DadoColetadoInput recusado = Montar("QUILOMBOLA", 3).DoTipo("TIPO_INEXISTENTE").Construir();
        Result<AplicacaoDeModeloDto> resultado = await cenario.AplicarAsync(Modelo(PapelDoFormularioDeTeste.Inscricao, [item, recusado], grupos: [grupo]));
        resultado.Errors.Select(static e => (e.Error.Code, e.Field)).Should().Equal(
            ("ItemFormulario.TipoDeCampoInvalido", "modelo.itens[1].apresentacao.tipoDeCampo"),
            ("DadoColetado.DadoDuplicado", "modelo.grupos[0].codigo"),
            ("DadoColetado.DadoDuplicado", "modelo.grupos[0].subitens[0].dadoCodigo"),
            ("GrafoFormulario.CitaDadoNaoConhecido", null));
    }

    [Fact]
    public async Task Aplicar_CitacaoEVinculoDesativado_DevolveAmbas()
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = new();
        DadoColetadoInput[] itens = [ItemQueCita(Item("CERTIFICADO", 0), "COR_RACA", "IGUAL", "AMARELA"),
            ItemQueCita(Item("QUILOMBOLA", 1), "AUSENTE", "IGUAL", true)];
        cenario.Catalogo.Add(Declarado("AUSENTE"));
        Result<AplicacaoDeModeloDto> resultado = await cenario.AplicarAsync(Modelo(PapelDoFormularioDeTeste.Inscricao, itens));
        resultado.Errors.Select(static e => (e.Error.Code, e.Field)).Should().Equal(
            (GrafoFormularioErrorCodes.CitaDadoNaoConhecido, null), (VinculoCatalogoErrorCodes.ValorDesativado, null));
    }

    [Fact]
    public async Task Aplicar_TituloInvalidoEVinculoDesativado_DevolveAmbas()
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = new();
        DadoColetadoInput item = ItemQueCita(Item("CERTIFICADO", 0), "COR_RACA", "IGUAL", "AMARELA");
        ModeloFormularioView modelo = Modelo(PapelDoFormularioDeTeste.Inscricao, [item]);
        modelo = modelo with { Conteudo = modelo.Conteudo with { Titulo = new string('A', FormaDoCabecalho.TituloMaxLength + 1) } };
        Result<AplicacaoDeModeloDto> resultado = await cenario.AplicarAsync(modelo);
        resultado.Errors.Select(static e => (e.Error.Code, e.Field)).Should().Equal(
            (EstruturaFormularioErrorCodes.TituloTamanho, "modelo.titulo"), (VinculoCatalogoErrorCodes.ValorDesativado, null));
    }
}
