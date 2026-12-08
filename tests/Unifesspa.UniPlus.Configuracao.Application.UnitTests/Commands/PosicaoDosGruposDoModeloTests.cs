namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands.CenarioDoHandlerDoModelo;

public sealed class PosicaoDosGruposDoModeloTests
{
    [Fact]
    public async Task Criar_GrupoNaoLidoAntesDeGrupoForaDeSecao_IdentificaOsDois()
    {
        GrupoColetadoInput primeiro = Grupo("COMPOSICAO_FAMILIAR") with { Ordem = null };
        GrupoColetadoInput segundo = Grupo("OUTRA_COMPOSICAO") with { PaginaCodigo = "AUSENTE", Ordem = 2 };
        Result<Guid> resultado = await new CenarioDoHandlerDoModelo().CriarAsync(Conteudo(Item("CERTIFICADO", 0)) with { Grupos = [primeiro, segundo] });
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("conteudo.grupos[0].ordem", "uniplus.validacao.obrigatorio"),
            ("conteudo.grupos[1].paginaCodigo", EstruturaFormularioErrorCodes.ItemForaDeSecao));
    }

    private static GrupoColetadoInput Grupo(string codigo) => EntradaDoGrupoColetadoDeTeste.Compondo(codigo, 1)
        .ComRotulo("Grupo").NaSecao("DADOS").ComOcorrencias(1, 10).ComObrigatoriedade("SEMPRE")
        .ComCampos(Campo("DECLARA_IRPF_MEMBRO_FAMILIA", 0)).Construir();
}
