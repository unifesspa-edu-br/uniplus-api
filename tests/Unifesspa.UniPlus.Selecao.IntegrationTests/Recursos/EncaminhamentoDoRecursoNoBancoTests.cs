namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos.CenarioDoRecursoGravado;
using static Unifesspa.UniPlus.Testes.Compartilhado.RecursoContraAClassificacaoDoPsr;

/// <summary>O encaminhamento gravado com a abertura do julgamento: um só por julgamento e versão, mesmo com dois recursos ao mesmo tempo.</summary>
[Trait("Category", "Integration")]
public sealed class EncaminhamentoDoRecursoNoBancoTests(InscricaoDbFixture fixture) : IClassFixture<InscricaoDbFixture>
{
    [Fact(DisplayName = "O recurso abre o julgamento já encaminhado à banca do edital em vigor, e a mensagem repetida não cria outro encaminhamento")]
    public async Task MensagemRepetida_FicaComUmEncaminhamento()
    {
        CenarioDoRecursoGravado cenario = await CriarAsync(fixture);
        Guid banca = await cenario.GravarBancaAsync();
        RecursoApresentado recurso = await RecorrerAsync(cenario);
        IRegistroCodecsEnvelope edital = EditalEmVigorDeTeste.PsrComBancas(banca);

        await ConsumirAsync(recurso, edital);
        await ConsumirAsync(recurso, edital);

        EncaminhamentoDoRecurso encaminhamento = (await JulgamentoAsync(recurso)).Encaminhamentos.Should().ContainSingle().Subject;
        (encaminhamento.Numero, encaminhamento.BancaId, encaminhamento.VersaoRegenteId)
            .Should().Be((1, banca, cenario.Prazo.VersaoConfiguracaoId));
    }

    [Fact(DisplayName = "O recurso que chega ao julgamento encaminhado não o encaminha de novo, mesmo com outra banca no edital em vigor")]
    public async Task RecursoSeguinteComOutraBancaNoEdital_MantemABanca()
    {
        CenarioDoRecursoGravado cenario = await CriarAsync(fixture);
        (Guid banca, Guid outra) = (await cenario.GravarBancaAsync(), Guid.CreateVersion7());
        RecursoApresentado primeiro = await RecorrerAsync(cenario);
        RecursoApresentado segundo = await RecorrerAsync(await cenario.EmOutroPrazoAsync());

        await ConsumirAsync(primeiro, EditalEmVigorDeTeste.PsrComBancas(banca));
        await ConsumirAsync(segundo, EditalEmVigorDeTeste.PsrComBancas(outra));

        JulgamentoDeRecurso julgamento = await JulgamentoAsync(primeiro);
        julgamento.Recursos.Should().HaveCount(2);
        julgamento.Encaminhamentos.Should().ContainSingle().Which.BancaId.Should().Be(banca);
    }

    [Fact(DisplayName = "Dois recursos que chegam juntos ao julgamento sem banca: um o encaminha, o outro falha pelo número repetido, e a repetição só o reúne")]
    public async Task DoisRecursosAoMesmoTempo_EncaminhamUmaVez()
    {
        CenarioDoRecursoGravado cenario = await CriarAsync(fixture);
        Guid banca = await cenario.GravarBancaAsync();
        RecursoApresentado queAbre = await AbrirJulgamentoSemBancaAsync(cenario);
        (RecursoApresentado primeiro, RecursoApresentado segundo) =
            (await RecorrerAsync(await cenario.EmOutroPrazoAsync()), await RecorrerAsync(await cenario.EmOutroPrazoAsync()));

        IRegistroCodecsEnvelope edital = EditalEmVigorDeTeste.PsrComBancas(banca);
        await ConsumoDoRecursoApresentado.ExigirQueOSegundoFalheAsync(
            fixture, primeiro, segundo, edital, IJulgamentosDeRecurso.ChaveDoNumeroDoEncaminhamento);
        await ConsumirAsync(segundo, edital);

        JulgamentoDeRecurso julgamento = await JulgamentoAsync(queAbre);
        julgamento.Recursos.Should().HaveCount(3);
        julgamento.Encaminhamentos.Should().ContainSingle().Which.BancaId.Should().Be(banca);
    }

    private static Task<RecursoApresentado> RecorrerAsync(CenarioDoRecursoGravado cenario) =>
        cenario.GravarAsync(Envio(CenarioDoRecursoGravado.Texto, DecisaoDaClassificacao));

    private async Task<RecursoApresentado> AbrirJulgamentoSemBancaAsync(CenarioDoRecursoGravado cenario)
    {
        RecursoApresentado recurso = await RecorrerAsync(cenario);
        await ConsumirAsync(recurso, EditalEmVigorDeTeste.PsrComBancas());

        return recurso;
    }

    private Task ConsumirAsync(RecursoApresentado recurso, IRegistroCodecsEnvelope edital) =>
        ConsumoDoRecursoApresentado.ConsumirEConfirmarAsync(fixture, recurso, edital);

    private async Task<JulgamentoDeRecurso> JulgamentoAsync(RecursoApresentado recurso)
    {
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        return await contexto.JulgamentosDeRecurso.AsNoTracking()
            .Include(static julgamento => julgamento.Recursos).Include(static julgamento => julgamento.Encaminhamentos).AsSplitQuery()
            .SingleAsync(julgamento => julgamento.InscricaoId == recurso.InscricaoId);
    }
}
