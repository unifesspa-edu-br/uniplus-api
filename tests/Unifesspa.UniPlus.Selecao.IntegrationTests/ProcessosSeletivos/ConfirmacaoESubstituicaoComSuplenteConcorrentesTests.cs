namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using AwesomeAssertions;



using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ApoioDoBloqueioDaBanca;

public sealed class ConfirmacaoESubstituicaoComSuplenteConcorrentesTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    [Fact]
    public async Task RegistrarComSuplente_ConfirmacaoRetemTrava_CompletaSemImpasse()
    {
        await using CenarioDeDesignacaoParaAutorizacao c = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture.CreateDbContext, 10, true);
        VinculosDaBanca banca = await c.BancaDaEtapaAsync(TipoDeBanca.Heteroidentificacao);
        DesignacaoNaBanca integrante = await PrepararComposicaoAsync(c, banca);
        await using TransacaoQueRetemBloqueios confirmacao = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        (await ConfirmarAsync(confirmacao, c, banca, CenarioDeDesignacaoParaAutorizacao.Inicio.AddDays(1))).IsSuccess.Should().BeTrue();
        await using TransacaoQueRetemBloqueios registro = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        Task<Result<Guid>> espera = RegistrarAsync(registro, c, banca, integrante.Id);
        await AguardarBloqueioAsync(fixture.ConnectionString, registro.Contexto);
        await confirmacao.ConfirmarAsync();
        Result<Guid> resultado = await espera.WaitAsync(EsperaMaxima);
        resultado.IsSuccess.Should().BeTrue();
        await registro.ConfirmarAsync();
        (await c.SubstituicoesDaBancaAsync(banca.BancaId)).Should().Be(1);
        (await c.PortariasComNumeroAsync("PORTARIA CONCORRENTE")).Should().Be(1);
    }

    private static async Task<DesignacaoNaBanca> PrepararComposicaoAsync(CenarioDeDesignacaoParaAutorizacao c, VinculosDaBanca banca)
    {
        await c.DesignarAsync(banca, new PessoaDaBanca("emissor", "presidente-etapa"), FuncaoNaBanca.Presidencia);
        await c.DesignarAsync(banca, new PessoaDaBanca("emissor", "vice-etapa"), FuncaoNaBanca.VicePresidencia);
        return await c.IncluirEmMontagemAsync(banca, new PessoaDaBanca("emissor", "integrante-etapa"), FuncaoNaBanca.Integrante);
    }

    private static Task<Result<Guid>> RegistrarAsync(TransacaoQueRetemBloqueios t, CenarioDeDesignacaoParaAutorizacao c, VinculosDaBanca b, Guid id)
    {
        RegistrarSubstituicaoNaBancaCommand comando = new(c.ProcessoId, b.FaseId, b.EtapaId, b.BancaId, id,
            new(null, new("emissor", "suplente-etapa", null, "portaria concorrente")),
            new(CenarioDeDesignacaoParaAutorizacao.Inicio.AddDays(2), CenarioDeDesignacaoParaAutorizacao.Inicio.AddDays(4), "motivo"));
        return MontarRegistro(t, comando, Cifra()).Handle(comando, default);
    }
}
