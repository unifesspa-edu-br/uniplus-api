namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using System.Globalization;
using System.Net;
using System.Text.Json;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

/// <summary>A decisão do recurso, o definitivo publicado e o que a pessoa candidata consulta em cada momento.</summary>
internal sealed partial class ResultadoIndeferidoNaAnaliseDeTeste
{
    /// <summary>A mesma situação, com a banca de recurso da fase deliberando pela regra informada.</summary>
    internal static Task<ResultadoIndeferidoNaAnaliseDeTeste> CriarComRegraDosRecursosAsync(
        CascadingFixture fixture, RegraDeDeliberacao regra) => CriarComOLaudoAsync(fixture, semBancaDeRecurso: false, regra);

    /// <summary>O que cada consulta do recurso devolve à pessoa candidata, no instante do relógio do cenário.</summary>
    internal async Task<Dictionary<string, string>> ConsultarComoCandidataAsync(Guid arquivo)
    {
        await using WebApplicationFactory<HostAssemblyMarker> servidor = ServidorNoRelogioDoCenario();
        using HttpClient cliente = servidor.CreateClient();
        return await RespostasDasRotasDoRecursoDeTeste.LerAsync(
            (rota, tipo) => InscricaoPelaBordaDeTeste.EnviarAsync(cliente, HttpMethod.Get, rota, tipo, null, null, null),
            Recursos, _prazoId, arquivo);
    }

    /// <summary>O recurso, como a pessoa candidata o recebe no instante do relógio do cenário.</summary>
    internal async Task<JsonElement> ObterRecursoComoCandidataAsync()
    {
        await using WebApplicationFactory<HostAssemblyMarker> servidor = ServidorNoRelogioDoCenario();
        using HttpClient cliente = servidor.CreateClient();
        return await PedirAsync(cliente, HttpMethod.Get, $"{Recursos}/{_prazoId}", "recurso", null, HttpStatusCode.OK);
    }

    /// <summary>
    /// A banca de recurso indefere, com o motivo do parecer, em decisão gravada direto no banco; sem votação onde uma só pessoa
    /// decide.
    /// </summary>
    internal async Task DecidirORecursoAsync(bool porUmaSoPessoa)
    {
        JulgamentoDeRecurso julgamento = await JulgamentoEncaminhadoAsync();
        string colunas = await DecisaoLegivelDeTeste.ColunasDaDecisaoAsync(
            _fixture.Factory.Services, Motivo.Id, SentidoDoMotivo.Desfavoravel);
        await (porUmaSoPessoa
            ? RecursoEncaminhadoNoBanco.DecidirPorUmaSoPessoaAsync(Designacoes.Contexto, julgamento, colunas)
            : RecursoEncaminhadoNoBanco.DecidirAsync(Designacoes.Contexto, julgamento, colunas));
    }

    /// <summary>
    /// Adianta o relógio do cenário para depois do fim do prazo e da decisão, publica nesse instante o resultado definitivo com o
    /// julgamento e adianta o relógio mais um minuto: as consultas seguintes acontecem depois da publicação.
    /// </summary>
    /// <returns>O instante da publicação.</returns>
    internal async Task<DateTimeOffset> PublicarODefinitivoAsync()
    {
        _dentroDoPrazo.Advance(TimeSpan.FromHours(3));
        DateTimeOffset agora = _dentroDoPrazo.GetUtcNow();
        // O banco não guarda frações menores que o microssegundo.
        DateTimeOffset publicadoEm = agora.AddTicks(-(agora.Ticks % TimeSpan.TicksPerSecond));
        await GravarODefinitivoAsync(publicadoEm);
        _dentroDoPrazo.Advance(TimeSpan.FromMinutes(1));
        return publicadoEm;
    }

    private WebApplicationFactory<HostAssemblyMarker> ServidorNoRelogioDoCenario() => _fixture.Factory.WithWebHostBuilder(
        builder => builder.ConfigureTestServices(services =>
            services.TrocarServicoDeTeste(ServiceDescriptor.Singleton<TimeProvider>(_dentroDoPrazo))));

    private async Task GravarODefinitivoAsync(DateTimeOffset publicadoEm)
    {
        JulgamentoDeRecurso julgamento = await JulgamentoEncaminhadoAsync();
        Guid chamada = julgamento.ChamadaId ?? throw new InvalidOperationException("O julgamento não é de uma chamada.");
        Guid ato = Guid.CreateVersion7();
        string sql = AtoDefinitivoDaChamada(ato, chamada, publicadoEm) + $"""
            INSERT INTO selecao.julgamentos_do_definitivo (id, ato_id, processo_seletivo_id, chamada_id, inscricao_id, julgamento_id)
            VALUES ('{Guid.CreateVersion7()}', '{ato}', '{ProcessoId}', '{chamada}', '{InscricaoId}', '{julgamento.Id}');
            """;
        await Designacoes.Contexto.Database.ExecuteSqlRawAsync(sql);
    }

    private static void DeclararOsRecursos(ProcessoSeletivo processo, RegraDeDeliberacao? regraDosRecursos)
    {
        PassosDaChamadaContestadaDeTeste.DeclararORecursoDaEtapa(processo, TipoMotivoDeDecisao.AnaliseDocumental);
        if (regraDosRecursos is not null)
        {
            CenarioDaVotacaoPelaApi.DeclararNosRecursos(processo, regraDosRecursos, forma: null, impedeQuemAvaliou: false);
        }
    }

    private string AtoDefinitivoDaChamada(Guid ato, Guid chamada, DateTimeOffset publicadoEm) => $"""
        INSERT INTO selecao.atos_do_processo
            (id, processo_seletivo_id, tipo_codigo, tipo_nome, assinante, data_do_ato, publicado_em,
             identificador_no_endereco_web_da_unidade_administradora, identificador_legivel_do_processo, documento_principal_id, created_at)
        SELECT '{ato}', '{ProcessoId}', 'RESULTADO', 'Resultado', 'Responsável', current_date,
            '{publicadoEm.ToString("O", CultureInfo.InvariantCulture)}', 'uni', 'processo', id, now()
        FROM selecao.documentos_a_publicar WHERE processo_seletivo_id = '{ProcessoId}' LIMIT 1;
        INSERT INTO selecao.publicacoes_com_contexto
            (ato_id, processo_seletivo_id, versao_configuracao_id, item_do_edital, chamada_id, ciclo, banca_id, antecessora_ato_id)
        SELECT '{ato}', '{ProcessoId}', id, 'fase:{Guid.CreateVersion7()}|RESULTADO|DEFINITIVO', '{chamada}', 1, NULL, NULL
        FROM selecao.versoes_configuracao WHERE processo_seletivo_id = '{ProcessoId}' LIMIT 1;

        """;
}
