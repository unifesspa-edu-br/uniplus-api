namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.ApoioDaColetaDeDados;

public sealed class GravacaoDeGrupoForaDeSecaoTests
{
    [Fact]
    public async Task Handle_GrupoForaDeSecao_RecusaNaPosicaoDoGrupo()
    {
        ProcessoSeletivo processo = ProcessoEmRascunho();
        Mocks mocks = NovosMocks(processo, processo.Id);
        Result resultado = await HandleAsync(mocks, ComGrupo(processo, Composicao() with { PaginaCodigo = "AUSENTE" }));
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("grupos[0].paginaCodigo", EstruturaFormularioErrorCodes.ItemForaDeSecao));
        processo.GruposColetados.Should().BeEmpty();
        await mocks.UnitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ItemSemOrdemEGrupoForaDeSecao_AcumulaRecusas()
    {
        ProcessoSeletivo processo = ProcessoEmRascunho();
        Mocks mocks = NovosMocks(processo, processo.Id);
        DefinirDadosColetadosCommand comando = ComGrupo(processo, Composicao() with { PaginaCodigo = "AUSENTE" });
        DadoColetadoInput item = comando.Itens![0] with { Ordem = null };
        Result resultado = await HandleAsync(mocks, comando with { Itens = [item] });
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("itens[0].ordem", CodigosDeValidacao.Obrigatorio),
            ("grupos[0].paginaCodigo", EstruturaFormularioErrorCodes.ItemForaDeSecao));
        processo.GruposColetados.Should().BeEmpty();
        await mocks.UnitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_GrupoSemOrdemAntesDeGrupoForaDeSecao_PreservaPosicaoEnviada()
    {
        ProcessoSeletivo processo = ProcessoEmRascunho();
        Mocks mocks = NovosMocks(processo, processo.Id);
        GrupoColetadoInput primeiro = Composicao() with { Ordem = null, Subitens = [Composicao().Subitens![0]] };
        GrupoColetadoInput segundo = OutroGrupo();
        Result resultado = await HandleAsync(mocks, ComGrupo(processo, primeiro) with { Grupos = [primeiro, segundo] });
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("grupos[0].ordem", CodigosDeValidacao.Obrigatorio),
            ("grupos[1].paginaCodigo", EstruturaFormularioErrorCodes.ItemForaDeSecao));
        processo.GruposColetados.Should().BeEmpty();
        await mocks.UnitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    private static GrupoColetadoInput OutroGrupo() => Composicao() with
    {
        Codigo = "OUTRO_GRUPO",
        Ordem = 2,
        PaginaCodigo = "AUSENTE",
        Subitens = [EntradaDoDadoColetadoDeTeste.Coletando("MENOR_SOB_GUARDA").ComRotulo("Campo").Construir()],
    };
}
