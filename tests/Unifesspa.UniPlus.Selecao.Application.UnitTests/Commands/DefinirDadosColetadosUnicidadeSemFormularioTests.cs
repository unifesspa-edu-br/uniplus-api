namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.ApoioDaColetaDeDados;

public sealed class DefinirDadosColetadosUnicidadeSemFormularioTests
{
    [Theory]
    [InlineData("codigo inválido!")]
    [InlineData("INEXISTENTE")]
    public async Task Handle_FormularioAusenteECodigoRepetido_DevolveAmbasAsRecusas(string codigo)
    {
        ProcessoSeletivo processo = ProcessoEmRascunho();
        Mocks mocks = NovosMocks(processo, processo.Id);
        Result resultado = await HandleAsync(mocks, new DefinirDadosColetadosCommand(processo.Id, codigo, [Item(0), Item(1)]));
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            (null, GrafoFormularioErrorCodes.DadoDuplicado), (null, FormularioProcessoErrorCodes.NaoEncontrado));
        await mocks.UnitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("codigo inválido!")]
    [InlineData("INEXISTENTE")]
    public async Task Handle_FormularioAusenteEOrdemRepetida_DevolveTodasAsRecusas(string codigo)
    {
        await ConferirAsync(codigo, [Item(0), Item(0)], null,
            [(null, GrafoFormularioErrorCodes.OrdemDuplicada), (null, GrafoFormularioErrorCodes.DadoDuplicado)]);
    }

    [Theory]
    [InlineData("codigo inválido!")]
    [InlineData("INEXISTENTE")]
    public async Task Handle_FormularioAusenteEItemRecusado_DevolveTodasAsRecusas(string codigo)
    {
        DadoColetadoInput invalido = EntradaDoDadoColetadoDeTeste.Coletando("COR_RACA", 0).ComRotulo("Cor").DoTipo("INVALIDO").Construir();
        await ConferirAsync(codigo, [invalido, Item(1)], null,
            [("itens[0].apresentacao.tipoDeCampo", ItemFormularioErrorCodes.TipoDeCampoInvalido), (null, GrafoFormularioErrorCodes.DadoDuplicado)]);
    }

    [Theory]
    [InlineData("codigo inválido!")]
    [InlineData("INEXISTENTE")]
    public async Task Handle_FormularioAusenteEGruposRepetidos_DevolveTodasAsRecusas(string codigo)
    {
        GrupoColetadoInput grupo = Composicao();
        await ConferirAsync(codigo, [], [grupo, grupo with { Ordem = 2 }],
            [(null, GrafoFormularioErrorCodes.DadoDuplicado), (null, GrafoFormularioErrorCodes.DadoDuplicado), (null, GrafoFormularioErrorCodes.DadoDuplicado)]);
    }

    [Theory]
    [InlineData("codigo inválido!")]
    [InlineData("INEXISTENTE")]
    public async Task Handle_FormularioAusenteECodigoDeCalculo_DevolveTodasAsRecusas(string codigo)
    {
        ProcessoSeletivo processo = ProcessoEmRascunho();
        ConfiguracaoDerivacaoDado calculo = ConfiguracaoDerivacaoDado.Criar("COR_RACA", [RegraDerivacaoConfigurada.Criar(0, null, []).Value!]).Value!;
        processo.DefinirRegrasDerivacao([calculo]).IsSuccess.Should().BeTrue();
        await ConferirAsync(codigo, [Item(0)], null, [("itens", ConfiguracaoDerivacaoDadoErrorCodes.CodigoDadoDuplicado)], processo);
    }

    private static async Task ConferirAsync(string codigo, IReadOnlyList<DadoColetadoInput> itens, IReadOnlyList<GrupoColetadoInput>? grupos,
        (string? Field, string Code)[] esperados, ProcessoSeletivo? processo = null)
    {
        processo ??= ProcessoEmRascunho();
        Mocks mocks = NovosMocks(processo, processo.Id);
        Result resultado = await HandleAsync(mocks, new DefinirDadosColetadosCommand(processo.Id, codigo, itens, grupos));
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal([.. esperados, (null, FormularioProcessoErrorCodes.NaoEncontrado)]);
        processo.DadosColetados.Should().BeEmpty();
        await mocks.UnitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    private static DadoColetadoInput Item(int ordem) => EntradaDoDadoColetadoDeTeste.Coletando("COR_RACA", ordem)
        .ComRotulo("Cor").DoTipo("ESCOLHA_UNICA").Construir();
}
