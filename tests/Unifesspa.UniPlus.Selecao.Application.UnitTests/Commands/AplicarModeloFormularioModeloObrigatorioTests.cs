namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// O modelo ausente é recusado como campo obrigatório, na mesma resposta das demais recusas; o modelo informado
/// que não existe continua recusado como inexistente.
/// </summary>
public sealed class AplicarModeloFormularioModeloObrigatorioTests
{
    private readonly CenarioDaAplicacaoDoModeloDeFormulario _cenario = new();

    [Fact(DisplayName = "Aplicar sem o modelo é recusado como modelo obrigatório")]
    public async Task Handle_SemModelo_RecusaComoObrigatorio()
    {
        FormularioDeTeste.GarantirFormulario(_cenario.Processo, PapelDoFormularioDeTeste.Inscricao);

        Result<AplicacaoDeModeloDto> resultado = await _cenario.AplicarSemModeloAsync(PapelDoFormularioDeTeste.Inscricao.Codigo());

        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().ContainSingle().Which.Should().Be(("modeloId", CodigosDeValidacao.Obrigatorio));
    }

    [Fact(DisplayName = "Aplicar sem o modelo e ao formulário que o processo não tem devolve as duas recusas juntas")]
    public async Task Handle_SemModeloEFormularioInexistente_RecusaOsDois()
    {
        Result<AplicacaoDeModeloDto> resultado = await _cenario.AplicarSemModeloAsync("FORMULARIO_QUE_NAO_EXISTE");

        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("formularioCodigo", FormularioProcessoErrorCodes.FormularioInexistente),
            ("modeloId", CodigosDeValidacao.Obrigatorio));
    }

    [Fact(DisplayName = "Aplicar o modelo informado que não existe continua recusado como inexistente")]
    public async Task Handle_ModeloInformadoInexistente_RecusaComoInexistente()
    {
        Result<AplicacaoDeModeloDto> resultado = await _cenario.AplicarAsync(Guid.NewGuid());

        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().ContainSingle().Which.Should().Be(("modeloId", AplicacaoDeModeloErrorCodes.ModeloInexistente));
    }
}
