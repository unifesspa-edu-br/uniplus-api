namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.CheckpointsDoEnvelopeFechado;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.PassosDoEnvelopeFechado;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.PayloadsDoEnvelopeFechado;

/// <summary>
/// A declaração, pelo HTTP, do recurso contra o resultado num processo do ciclo completo: o calendário de dias úteis, o formulário do
/// recurso, o cronograma com a regra e a banca de recursos, e a contagem de prazo. Quem chama pode ajustar as fases antes da gravação.
/// </summary>
internal static class RecursoDoResultadoPeloEndpointDeTeste
{
    internal static async Task DeclararRecursoDoResultadoAsync(Cenario cenario, Action<JsonArray>? ajustarAsFases = null)
    {
        await PrepararCalendarioAsync(cenario);
        await DeclararFormularioDoRecursoAsync(cenario);
        JsonArray fases = JsonSerializer.SerializeToNode(CronogramaDeFases(cenario.Ctx.Catalogos))!.AsArray();
        fases[1]!["regraRecurso"] = RegraDoResultado();
        fases[1]!["bancasRequeridas"]!.AsArray().Add(JsonSerializer.SerializeToNode(BancaDoTipo(await TipoDaBancaDeRecursosAsync(cenario), todasModalidades: true)));
        ajustarAsFases?.Invoke(fases);
        await ExecutarPassoAsync(() => cenario.Ctx.EnviarAsync(HttpMethod.Put, $"{ContextoDoEnvelopeFechado.Rota}/{cenario.Ctx.ProcessoId}/cronograma-fases", fases), HttpStatusCode.NoContent, "PUT cronograma", "/cronograma-fases");
        await ExecutarPassoAsync(() => cenario.Ctx.EnviarAsync(HttpMethod.Put, $"{ContextoDoEnvelopeFechado.Rota}/{cenario.Ctx.ProcessoId}/algoritmo-contagem-prazo", new { codigo = ConvencaoDeContagemDoPrazo.AvancaDataUtil.Codigo(), versao = "v1" }), HttpStatusCode.NoContent, "PUT contagem de prazo", "/algoritmo-contagem-prazo");
    }

    private static JsonObject RegraDoResultado()
    {
        JsonObject regra = RegraDeRecursoAncoradaNoResultado();
        regra["formularioCodigo"] = "RECURSO_RESULTADO";
        regra["admiteInstanciaSuperior"] = false;
        regra.Remove("prazoSegundaInstanciaValor");
        regra.Remove("prazoSegundaInstanciaUnidade");
        regra["procedimentos"] = ProcedimentosDoResultado();
        return regra;
    }

    private static JsonArray ProcedimentosDoResultado() => new(
        Procedimento("HOMOLOGACAO_DAS_INSCRICOES"), Procedimento("ANALISE_DOCUMENTAL"));

    private static JsonObject Procedimento(string tipo) => new()
    {
        ["tipoDeDecisao"] = tipo,
        ["regraCodigo"] = "PROCEDIMENTO_RECURSO_RECORRECAO",
        ["regraVersao"] = "v1",
    };

    private static async Task PrepararCalendarioAsync(Cenario cenario)
    {
        await using AsyncServiceScope scope = cenario.Api.Services.CreateAsyncScope();
        UniPlusDbContext banco = scope.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        await ProcessoSeletivoPublicavelSeeder.GarantirCalendarioVigenteDoRecursoAsync(banco, new() { Nome = "Processo de teste", ComCicloDeRecurso = true });
    }

    private static async Task DeclararFormularioDoRecursoAsync(Cenario cenario)
    {
        Guid fase = (await cenario.Ctx.ObterProcessoAsync()).CronogramaFases.Single(f => f.TipoFase.OrigemId == cenario.Ctx.Catalogos.FaseDeResultadoId).Id;
        object formulario = new
        {
            faseId = fase,
            titulo = "Recurso",
            obrigatorio = false,
            paginas = new object[]
        {
            new { codigo = "DADOS", ordem = 0, tipo = "SECAO", bloco = (string?)null, apresentacao = new { titulo = "Dados" } },
            new { codigo = "REVISAO", ordem = 1, tipo = "BLOCO", bloco = "REVISAO_E_ACEITE", apresentacao = new { titulo = "Revisão e aceite" } },
        }
        };
        await ExecutarPassoAsync(() => cenario.Ctx.EnviarAsync(HttpMethod.Put, $"/api/selecao/admin/processos-seletivos/{cenario.Ctx.ProcessoId}/formularios/RECURSO_RESULTADO", formulario), HttpStatusCode.NoContent, "PUT formulário de recurso", "/formularios/RECURSO_RESULTADO");
    }

    private static async Task<Guid> TipoDaBancaDeRecursosAsync(Cenario cenario)
    {
        await using AsyncServiceScope scope = cenario.Api.Services.CreateAsyncScope();
        UniPlusDbContext banco = scope.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        TipoBanca? tipo = await banco.TiposBanca.SingleOrDefaultAsync(b => b.Codigo == TipoDeBanca.AnaliseDeRecursos);
        if (tipo is not null) { return tipo.Id; }
        tipo = TipoBanca.Criar(TipoDeBanca.AnaliseDeRecursos.Codigo(), new DeclaracaoDoTipoDeBanca(
            "Banca de recursos", "RESULTADO_FINAL", Papel: PapelDaBanca.JulgaAPrimeiraInstancia.Codigo(), ExigeDuasOuMaisBancas: false, EncerraRecursoNaPrimeiraInstancia: false, TiposDeDecisaoJulgados: [])).Value!;
        banco.TiposBanca.Add(tipo);
        await banco.SaveChangesAsync();
        return tipo.Id;
    }
}
