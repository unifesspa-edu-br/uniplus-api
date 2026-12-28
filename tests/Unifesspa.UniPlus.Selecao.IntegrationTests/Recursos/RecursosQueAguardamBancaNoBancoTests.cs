namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using System.Net;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class RecursosQueAguardamBancaNoBancoTests(CascadingFixture fixture)
{
    [Fact(DisplayName = "Traz recursos com e sem chamada do lugar informado")]
    public async Task ListarQueAguardamBanca_ComESemChamada_DevolveOsDoLugar()
    {
        await using RecursoSemBancaPeloEndpoint cenario = await RecursoSemBancaPeloEndpoint.CriarAsync(fixture);
        JulgamentoDeRecurso fora = await cenario.GravarForaDeChamadaAsync(fixture);
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        IReadOnlyList<RecursoQueAguardaBanca> encontrados = await escopo.ServiceProvider.GetRequiredService<IJulgamentosDeRecurso>().ListarQueAguardamBancaAsync(
            cenario.ProcessoId, [cenario.Julgamento.Contestada.Lugar]);
        encontrados.Should().HaveCount(2);
        encontrados.Single(item => item.JulgamentoId == cenario.JulgamentoId).ChamadaId.Should().Be(cenario.Julgamento.ChamadaId);
        encontrados.Single(item => item.JulgamentoId == fora.Id).ChamadaId.Should().BeNull();
    }

    [Fact(DisplayName = "Exclui recurso encaminhado e recursos de outro processo ou lugar")]
    public async Task ListarQueAguardamBanca_EncaminhadoOutroProcessoOuLugar_NaoDevolve()
    {
        await using RecursoSemBancaPeloEndpoint cenario = await RecursoSemBancaPeloEndpoint.CriarAsync(fixture);
        await using RecursoSemBancaPeloEndpoint outro = await RecursoSemBancaPeloEndpoint.CriarAsync(fixture);
        await cenario.DefinirModoAsync(FormaDeEncaminhamento.Manual);
        using HttpResponseMessage resposta = await cenario.IndicarAsync(cenario.BancaId);
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent);
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        IJulgamentosDeRecurso repositorio = escopo.ServiceProvider.GetRequiredService<IJulgamentosDeRecurso>();
        (await repositorio.ListarQueAguardamBancaAsync(cenario.ProcessoId, [cenario.Julgamento.Contestada.Lugar])).Should().BeEmpty();
        (await repositorio.ListarQueAguardamBancaAsync(outro.ProcessoId, [LugarDaDecisao.DaEtapa(Guid.NewGuid())])).Should().BeEmpty();
        (await repositorio.ListarQueAguardamBancaAsync(cenario.ProcessoId, [outro.Julgamento.Contestada.Lugar]))
            .Should().NotContain(item => item.JulgamentoId == outro.JulgamentoId);
    }

    [Fact(DisplayName = "Lista vazia de lugares ou identificadores não consulta o banco")]
    public async Task Listar_SemLugaresOuIdentificadores_DevolveVazio()
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        IJulgamentosDeRecurso repositorio = escopo.ServiceProvider.GetRequiredService<IJulgamentosDeRecurso>();
        await escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>().DisposeAsync();
        (await repositorio.ListarQueAguardamBancaAsync(Guid.NewGuid(), [])).Should().BeEmpty();
        (await repositorio.ListarParaEncaminharAsync(Guid.NewGuid(), [])).Should().BeEmpty();
    }

    [Fact(DisplayName = "Ordena pelo identificador e mostra a data de apresentação do recurso")]
    public async Task ListarQueAguardamBanca_ComDoisRecursos_OrdenaPeloIdentificador()
    {
        await using RecursoSemBancaPeloEndpoint cenario = await RecursoSemBancaPeloEndpoint.CriarAsync(fixture);
        JulgamentoDeRecurso fora = await cenario.GravarForaDeChamadaAsync(fixture);
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        IReadOnlyList<RecursoQueAguardaBanca> encontrados = await escopo.ServiceProvider.GetRequiredService<IJulgamentosDeRecurso>().ListarQueAguardamBancaAsync(
            cenario.ProcessoId, [cenario.Julgamento.Contestada.Lugar]);
        encontrados.Select(static item => item.JulgamentoId).Should().Equal(new[] { cenario.JulgamentoId, fora.Id }.Order());
        encontrados.Single(item => item.JulgamentoId == cenario.JulgamentoId).ApresentadoEm.Should().BeBefore(cenario.Julgamento.AbertoEm);
    }

    [Fact(DisplayName = "Traz recursos dos julgamentos ainda sem encaminhamento")]
    public async Task ListarParaEncaminhar_ComEncaminhado_DevolveDemaisComRecursosSemRastrear()
    {
        await using RecursoSemBancaPeloEndpoint cenario = await RecursoSemBancaPeloEndpoint.CriarAsync(fixture);
        JulgamentoDeRecurso fora = await cenario.GravarForaDeChamadaAsync(fixture);
        await cenario.DefinirModoAsync(FormaDeEncaminhamento.Manual);
        using HttpResponseMessage resposta = await cenario.IndicarAsync(cenario.BancaId);
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent);
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        IReadOnlyList<JulgamentoDeRecurso> encontrados = await escopo.ServiceProvider.GetRequiredService<IJulgamentosDeRecurso>().ListarParaEncaminharAsync(
            cenario.ProcessoId, [cenario.JulgamentoId, fora.Id]);
        JulgamentoDeRecurso encontrado = encontrados.Should().ContainSingle().Subject;
        encontrado.Id.Should().Be(fora.Id);
        encontrado.Recursos.Should().ContainSingle();
        escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>().Entry(encontrado).State.Should().Be(EntityState.Detached);
    }
}
