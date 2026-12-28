namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ApoioDoBloqueioDaBanca;

/// <summary>Quem muda a composição durante o encerramento da banca espera o fim dele e já a encontra encerrada.</summary>
public sealed class ComposicaoEsperaOEncerramentoDaBancaTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    [Fact(DisplayName = "Incluir espera o encerramento da banca, é recusado e não grava ninguém")]
    public async Task Incluir_EncerramentoRetemABanca_EsperaERecusa()
    {
        await using CenarioDeBancasDaMesmaAnalise c = await CenarioDeBancasDaMesmaAnalise.CriarAsync(fixture);
        VinculosDaBanca banca = await c.CadastrarAsync();
        Guid pessoa = (await c.Processo.IncluirNaPortariaAsync(new("emissor", "nova"))).Id;

        IReadOnlyList<string> recusas = await TentarDuranteOEncerramentoAsync(
            c, banca, async inclusao => (await IncluirAsync(inclusao, c, banca, pessoa)).Errors);

        recusas.Should().Equal(CadastroDaBancaErrorCodes.BancaEncerrada);
        (await c.Processo.DesignacoesDaBancaAsync(banca.BancaId)).Should().BeEmpty();
    }

    [Fact(DisplayName = "Revogar espera o encerramento da banca, é recusado e mantém a designação")]
    public async Task Revogar_EncerramentoRetemABanca_EsperaERecusa()
    {
        await using CenarioDeBancasDaMesmaAnalise c = await CenarioDeBancasDaMesmaAnalise.CriarAsync(fixture);
        VinculosDaBanca banca = await c.CadastrarAsync();
        await c.DesignarAPessoaAsync(banca);
        Guid designacao = (await c.Processo.DesignacoesDaBancaAsync(banca.BancaId)).Single().Id;

        IReadOnlyList<string> recusas = await TentarDuranteOEncerramentoAsync(
            c, banca, async revogacao => (await RevogarAsync(revogacao, c.Processo, banca, designacao)).Errors);

        recusas.Should().Equal(CadastroDaBancaErrorCodes.BancaEncerrada);
        (await c.Processo.DesignacoesDaBancaAsync(banca.BancaId)).Single().RevogadaEm.Should().BeNull();
    }

    // Começa a operação com o encerramento ainda não confirmado, e só o confirma quando ela já espera por ele.
    private async Task<IReadOnlyList<string>> TentarDuranteOEncerramentoAsync(CenarioDeBancasDaMesmaAnalise c, VinculosDaBanca banca,
        Func<TransacaoQueRetemBloqueios, Task<IReadOnlyList<FieldError>>> operar)
    {
        await using TransacaoQueRetemBloqueios encerramento = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        await EncerrarSemConfirmarAsync(encerramento, c.Processo.ProcessoId, banca.BancaId);
        await using TransacaoQueRetemBloqueios operacao = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        Task<IReadOnlyList<FieldError>> tentativa = operar(operacao);
        await AguardarBloqueioAsync(fixture.ConnectionString, operacao.Contexto, pidBloqueador: PidDoBackend(encerramento.Contexto));
        await encerramento.ConfirmarAsync();

        IReadOnlyList<FieldError> erros = await tentativa.WaitAsync(EsperaMaxima);
        await operacao.ConfirmarAsync();
        return [.. erros.Select(static erro => erro.Error.Code)];
    }

    private static async Task EncerrarSemConfirmarAsync(TransacaoQueRetemBloqueios encerramento, Guid processo, Guid banca)
    {
        await Repositorio(encerramento, EsperaMaxima).TravarParaEncaminharAsync(processo, [banca], default);
        CadastroDaBanca cadastro = await encerramento.Contexto.Set<CadastroDaBanca>().SingleAsync(item => item.Id == banca);
        cadastro.Encerrar(CenarioDeDesignacaoParaAutorizacao.Presidente, CenarioDeDesignacaoParaAutorizacao.Inicio).IsSuccess.Should().BeTrue();
        await encerramento.Contexto.SaveChangesAsync();
    }

    private static Task<Result<Guid>> IncluirAsync(TransacaoQueRetemBloqueios t, CenarioDeBancasDaMesmaAnalise c, VinculosDaBanca b,
        Guid pessoa) => MontarIntegrantes(t, b).Handle(new IncluirIntegranteNaComposicaoCommand(c.Processo.ProcessoId, b.FaseId, b.EtapaId,
            b.BancaId, pessoa, TitularidadeNaBanca.Titular, FuncaoNaBanca.Integrante, CenarioDeDesignacaoParaAutorizacao.Inicio, null), default);
}
