namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.ApoioDaColetaDeDados;

public sealed class DefinirDadosColetadosFormularioAusenteTests
{
    private static DadoColetadoInput ItemSemOrdem() =>
        EntradaDoDadoColetadoDeTeste.Coletando("COR_RACA").ComRotulo("Campo").DoTipo("ESCOLHA_UNICA").Construir() with { Ordem = null };

    [Theory]
    [InlineData("codigo inválido!")]
    [InlineData("INEXISTENTE")]
    public async Task Handle_FormularioAusenteEItemRecusado_DevolveAsRecusas(string codigo)
    {
        ProcessoSeletivo processo = ProcessoEmRascunho();
        Mocks mocks = NovosMocks(processo, processo.Id);
        Result resultado = await HandleAsync(mocks, new(processo.Id, codigo, [ItemSemOrdem()]));
        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("itens[0].ordem", CodigosDeValidacao.Obrigatorio), (null, FormularioProcessoErrorCodes.NaoEncontrado));
        await mocks.UnitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
        processo.DadosColetados.Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_FormularioInexistenteSemOutrasRecusas_DevolveNaoEncontrado()
    {
        ProcessoSeletivo processo = ProcessoEmRascunho();
        Mocks mocks = NovosMocks(processo, processo.Id);
        Result resultado = await HandleAsync(mocks, new(processo.Id, "INEXISTENTE", []));
        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal((null, FormularioProcessoErrorCodes.NaoEncontrado));
        resultado.Error.Should().Be(RegrasDosFormularios.FormularioNaoEncontrado());
        await mocks.UnitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_CodigoInvalidoEGrupoRecusado_DevolveAsRecusas()
    {
        ProcessoSeletivo processo = ProcessoEmRascunho();
        Mocks mocks = NovosMocks(processo, processo.Id);
        GrupoColetadoInput grupo = Composicao() with { Ordem = null };
        Result resultado = await HandleAsync(mocks, new(processo.Id, "codigo inválido!", [], [grupo]));
        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("grupos[0].ordem", CodigosDeValidacao.Obrigatorio), (null, FormularioProcessoErrorCodes.NaoEncontrado));
        await mocks.UnitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }
}
