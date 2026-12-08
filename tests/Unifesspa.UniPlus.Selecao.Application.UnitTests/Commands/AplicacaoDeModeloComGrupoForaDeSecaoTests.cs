namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.CenarioDaAplicacaoDoModeloDeFormulario;

public sealed class AplicacaoDeModeloComGrupoForaDeSecaoTests
{
    [Fact]
    public async Task Aplicar_GrupoForaDeSecao_RecusaNoGrupo()
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = new();
        GrupoColetadoInput grupo = Composicao(Campo("DECLARA_IRPF_MEMBRO_FAMILIA", 0)) with { PaginaCodigo = "AUSENTE" };
        ModeloFormularioView modelo = Modelo(PapelDoFormularioDeTeste.Habilitacao, [Item("CERTIFICADO", 0)], grupos: [grupo]);
        Result<AplicacaoDeModeloDto> resultado = await cenario.AplicarAsync(PapelDoFormularioDeTeste.Habilitacao, modelo);
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("modelo.grupos[0].paginaCodigo", EstruturaFormularioErrorCodes.ItemForaDeSecao));
    }
}
