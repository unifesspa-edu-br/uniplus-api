namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.CenarioDaAplicacaoDoModeloDeFormulario;

public sealed class AplicacaoDeModeloComCodigoRepetidoTests
{
    private readonly CenarioDaAplicacaoDoModeloDeFormulario _cenario = new();

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Handle_RepeticaoEVinculoRecusado_AcumulaRecusas(bool comCitacao)
    {
        _cenario.Catalogo.Add(Declarado("AUSENTE"));
        GrupoColetadoInput grupo = Composicao(Campo("DECLARA_IRPF_MEMBRO_FAMILIA", 0)) with { Codigo = "COR_RACA" };
        DadoColetadoInput vinculo = ItemQueCita(Item("CERTIFICADO", 2), "COR_RACA", "IGUAL", "AMARELA");
        DadoColetadoInput[] itens = comCitacao ? [vinculo, ItemQueCita(Item("QUILOMBOLA", 3), "AUSENTE", "IGUAL", true)] : [vinculo];
        Result<AplicacaoDeModeloDto> resultado = await _cenario.AplicarAsync(Modelo(PapelDoFormularioDeTeste.Inscricao, itens, grupos: [grupo]));
        (string, string?)[] esperadas = comCitacao
            ? [(GrafoFormularioErrorCodes.DadoDuplicado, null), (GrafoFormularioErrorCodes.CitaDadoNaoConhecido, null), (VinculoCatalogoErrorCodes.ValorDesativado, null)]
            : [(GrafoFormularioErrorCodes.DadoDuplicado, null), (VinculoCatalogoErrorCodes.ValorDesativado, null)];
        resultado.Errors.Select(static e => (e.Error.Code, e.Field)).Should().Equal(esperadas);
    }

    [Fact]
    public async Task Handle_GrupoDeOutroFormularioECitacaoIndependente_RecusaAmbos()
    {
        GrupoColetadoInput grupo = Composicao(Campo("DECLARA_IRPF_MEMBRO_FAMILIA", 0));
        Result<AplicacaoDeModeloDto> anterior = await _cenario.AplicarAsync(PapelDoFormularioDeTeste.Habilitacao,
            Modelo(PapelDoFormularioDeTeste.Habilitacao, [], grupos: [grupo]));
        anterior.IsSuccess.Should().BeTrue(anterior.Error?.Message);
        DadoColetadoInput item = ItemQueCita(Item("CERTIFICADO", 2), "QUILOMBOLA", "IGUAL", true);
        Result<AplicacaoDeModeloDto> resultado = await _cenario.AplicarAsync(Modelo(PapelDoFormularioDeTeste.Inscricao, [item], grupos: [grupo]));
        resultado.Errors.Select(static e => (e.Error.Code, e.Field)).Should().Equal(
            ("DadoColetado.DadoDuplicado", "modelo.grupos[0].codigo"),
            ("DadoColetado.DadoDuplicado", "modelo.grupos[0].subitens[0].dadoCodigo"),
            ("GrafoFormulario.CitaDadoNaoConhecido", null));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Handle_GrupoRepetidoECitacaoIndependente_RecusaAmbos(bool comRecusaDaAplicacao)
    {
        _cenario.Catalogo.Add(Declarado("AUSENTE"));
        GrupoColetadoInput grupo = Composicao(Campo("DECLARA_IRPF_MEMBRO_FAMILIA", 0)) with { Codigo = "COR_RACA" };
        DadoColetadoInput citado = ItemQueCita(Item("CERTIFICADO", 2), "AUSENTE", "IGUAL", true);
        DadoColetadoInput[] itens = comRecusaDaAplicacao
            ? [citado, Montar("QUILOMBOLA", 3).DoTipo("TIPO_INEXISTENTE").Construir()] : [citado];
        Result<AplicacaoDeModeloDto> resultado = await _cenario.AplicarAsync(Modelo(PapelDoFormularioDeTeste.Inscricao, itens, grupos: [grupo]));
        (string Code, string? Field)[] esperadas = comRecusaDaAplicacao
            ? [(ItemFormularioErrorCodes.TipoDeCampoInvalido, "modelo.itens[1].apresentacao.tipoDeCampo"),
                (GrafoFormularioErrorCodes.DadoDuplicado, null), (GrafoFormularioErrorCodes.CitaDadoNaoConhecido, null)]
            : [(GrafoFormularioErrorCodes.DadoDuplicado, null), (GrafoFormularioErrorCodes.CitaDadoNaoConhecido, null)];
        resultado.Errors.Select(static e => (e.Error.Code, e.Field)).Should().Equal(esperadas);
    }
}
