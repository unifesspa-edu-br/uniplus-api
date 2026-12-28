namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Portarias;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Portarias;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ApoioDoBloqueioDaBanca;

/// <summary>Duas alterações do contato da mesma pessoa ao mesmo tempo, com o banco real.</summary>
public sealed class ConcorrenciaDoContatoDaPessoaTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    [Theory(DisplayName = "A segunda de duas alterações simultâneas do contato recebe o conflito e um só contato fica gravado")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AlterarContato_DuasAoMesmoTempo_SegundaRecebeConflito(bool comContatoGravado)
    {
        await using CenarioDeDesignacaoParaAutorizacao c = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        (PortariaDeDesignacao portaria, Guid pessoaId) = await PessoaNaPortariaAsync(c, comContatoGravado);
        await using TransacaoQueRetemBloqueios primeira = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        (await AlterarAsync(primeira, portaria, pessoaId, "(94) 98888-0000")).IsSuccess.Should().BeTrue();
        await using TransacaoQueRetemBloqueios segunda = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        Task<Result> espera = AlterarAsync(segunda, portaria, pessoaId, "(94) 97777-0000");
        await AguardarBloqueioAsync(fixture.ConnectionString, segunda.Contexto, pidBloqueador: PidDoBackend(primeira.Contexto));
        await primeira.ConfirmarAsync();

        (await espera.WaitAsync(EsperaMaxima)).Error!.Code.Should().Be(PortariaErrorCodes.ContatoAlteradoAoMesmoTempo);
        (await c.Contexto.Set<ContatoParaPortariaRecord>().AsNoTracking()
            .CountAsync(contato => contato.ProcessoSeletivoId == c.ProcessoId)).Should().Be(1);
    }

    // Sem contato gravado é a pessoa que entrou na portaria antes de o contato ser pedido.
    private async Task<(PortariaDeDesignacao Portaria, Guid PessoaId)> PessoaNaPortariaAsync(
        CenarioDeDesignacaoParaAutorizacao c, bool comContatoGravado)
    {
        PortariaDeDesignacao portaria = await PortariasNoBancoDeTeste.CadastrarAsync(
            c.Contexto, c.ProcessoId, "PORTARIA 2/2025", (await c.BancaDaEtapaAsync()).BancaId);
        PessoaDaPortaria pessoa = await PortariasNoBancoDeTeste.IncluirAsync(c.Contexto, portaria.Id, new("emissor", "conta-a"));
        if (comContatoGravado)
        {
            await using TransacaoQueRetemBloqueios t = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
            (await AlterarAsync(t, portaria, pessoa.Id, "(94) 99999-0000")).IsSuccess.Should().BeTrue();
            await t.ConfirmarAsync();
        }

        return (portaria, pessoa.Id);
    }

    private static Task<Result> AlterarAsync(
        TransacaoQueRetemBloqueios t, PortariaDeDesignacao portaria, Guid pessoaId, string telefone) =>
        ApoioDaPortariaConcorrente.AlteracaoDeContato(t).Handle(
            new(portaria.ProcessoSeletivoId, portaria.Id, pessoaId, telefone, "maria@exemplo.test"), default);
}
