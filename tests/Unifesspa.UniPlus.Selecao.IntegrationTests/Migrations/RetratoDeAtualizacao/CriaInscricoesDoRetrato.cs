namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Migrations.RetratoDeAtualizacao;

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

internal static class CriaInscricoesDoRetrato
{
    internal static async Task ExecutarAsync(HttpClient cliente, IServiceProvider servicos, (Guid Psr, Guid Medicina) processos)
    {
        await CriarAsync(cliente, servicos, processos.Psr);
        await CriarAsync(cliente, servicos, processos.Medicina);
    }

    private static async Task CriarAsync(HttpClient cliente, IServiceProvider servicos, Guid identificadorDoProcesso)
    {
        string rota = $"/api/selecao/processos-seletivos/{identificadorDoProcesso}/inscricao";
        using HttpRequestMessage inicio = Pedido(HttpMethod.Post, rota, "inscricao");
        using HttpResponseMessage iniciada = await cliente.SendAsync(inicio);
        await ConferirAsync(iniciada, HttpStatusCode.OK);
        using HttpRequestMessage leitura = Pedido(HttpMethod.Get, rota, "inscricao");
        using HttpResponseMessage atual = await cliente.SendAsync(leitura);
        await ConferirAsync(atual, HttpStatusCode.OK);
        using HttpRequestMessage envio = Pedido(HttpMethod.Post, rota + "/envio", "recibo-da-inscricao");
        envio.Headers.TryAddWithoutValidation("If-Match", atual.Headers.ETag?.ToString() ?? throw new InvalidOperationException("Inscrição sem ETag."));
        FormularioApresentadoDoProcessoDto[] formularios = await LerFormulariosAsync(cliente, rota);
        envio.Content = JsonContent.Create(await ConteudoAsync(servicos, identificadorDoProcesso, formularios));
        using HttpResponseMessage enviada = await cliente.SendAsync(envio);
        await ConferirAsync(enviada, HttpStatusCode.OK);
    }

    internal static async Task<FormularioApresentadoDoProcessoDto[]> LerFormulariosAsync(HttpClient cliente, string rota)
    {
        using HttpRequestMessage pedido = Pedido(HttpMethod.Get, rota + "/formularios", "formularios-inscricao");
        using HttpResponseMessage resposta = await cliente.SendAsync(pedido);
        await ConferirAsync(resposta, HttpStatusCode.OK);
        return await resposta.Content.ReadFromJsonAsync<FormularioApresentadoDoProcessoDto[]>()
            ?? throw new InvalidOperationException("Formulários da inscrição ausentes.");
    }

    internal static async Task<InscricaoRequest> ConteudoAsync(IServiceProvider servicos, Guid identificadorDoProcesso, FormularioApresentadoDoProcessoDto[] formularios)
    {
        await using AsyncServiceScope escopo = servicos.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        ProcessoSeletivo processo = await ProcessoSeletivoRepositoryDeTeste.Criar(banco).ObterComConfiguracaoAsync(identificadorDoProcesso)
            ?? throw new InvalidOperationException("Processo publicado não encontrado.");
        ProcessoSeletivo modelo = ProcessosDeInscricaoDeTeste.NovoProcessoDeInscricao("Modelo do retrato");
        InscricaoRequest baseDoPedido = CenarioDeInscricaoPublicada.PedidoDeEnvio(modelo, RespostasDoProcesso());
        HashSet<string> campos = [.. formularios.SelectMany(f => f.Formulario.Coleta.Itens).Select(c => c.DadoCodigo)];
        Dictionary<string, JsonElement> respostas = baseDoPedido.Respostas!.Where(par => campos.Contains(par.Key))
            .ToDictionary(par => par.Key, par => par.Value, StringComparer.Ordinal);
        AceiteDeTermoInput[] aceites = [.. formularios.SelectMany(f => Aceites(f, respostas))];
        return PedidoDoProcesso(processo, respostas, aceites);
    }

    private static InscricaoRequest PedidoDoProcesso(ProcessoSeletivo processo, Dictionary<string, JsonElement> respostas, AceiteDeTermoInput[] aceites)
    {
        Guid oferta = processo.DistribuicaoVagas.First().OfertaCursoOrigemId;
        Guid? listaDeEspera = processo.OpcoesDeCurso.IndicaCursoDaListaDeEspera ? oferta : null;
        return new InscricaoRequest(oferta, respostas, null, aceites, OfertaCursoListaDeEsperaId: listaDeEspera);
    }

    private static AceiteDeTermoInput[] Aceites(FormularioApresentadoDoProcessoDto formulario, Dictionary<string, JsonElement> respostas)
    {
        Result<DefinicaoFormulario> conversao = formulario.Formulario.Regras.ParaDefinicao();
        if (conversao.IsFailure) throw new InvalidOperationException("Regras do formulário publicado inválidas.");
        DefinicaoFormulario definicao = new([], conversao.Value!.Termos, []);
        Dictionary<string, DadoResolvido> dados = respostas.ToDictionary(par => par.Key, par => DadoResolvido.Resolvido(par.Value), StringComparer.Ordinal);
        dados["MODALIDADE"] = DadoResolvido.Resolvido(JsonSerializer.SerializeToElement(new[] { "AC" }));
        AvaliacaoFormulario avaliacao = AvaliadorFormulario.Avaliar(definicao, EntradaAvaliacaoFormulario.SoComRespostas(respostas) with { DadosConhecidos = dados });
        if (avaliacao.Termos.Any(termo => termo.Visivel == Ternario.Indeterminado)) throw new InvalidOperationException("Exibição de termo indeterminada.");
        return [.. formulario.Formulario.Termos.Where(termo => avaliacao.Termos.Any(avaliado => avaliado.Codigo == termo.CodigoNasRegras && avaliado.Visivel == Ternario.Verdadeiro))
            .Select(termo => new AceiteDeTermoInput(formulario.Codigo, termo.Codigo, termo.VersaoId, termo.Conteudo.HashVersao))];
    }

    private static Dictionary<string, JsonElement> RespostasDoProcesso()
    {
        Dictionary<string, JsonElement> respostas = ProcessoComMatrizDaLeiDeTeste.RespostasDaOrigemEDasCotas(OrigemEscolar.Privada, false, false, false);
        foreach (string codigo in new[] { "CONCORRER_PCD", "CONCORRER_EP", "CONCORRER_PPI", "CONCORRER_Q", "CONCORRER_RENDA" })
        {
            respostas.Remove(codigo);
        }
        respostas["NACIONALIDADE"] = JsonSerializer.SerializeToElement("NATO");
        respostas["COR_RACA"] = JsonSerializer.SerializeToElement("BRANCA");
        respostas["EDICOES_DO_ENEM"] = JsonSerializer.SerializeToElement(new[] { "2026" });
        respostas["SOLICITA_FATOR_ATENUACAO"] = JsonSerializer.SerializeToElement(false);
        respostas["PCD"] = JsonSerializer.SerializeToElement(false);
        return respostas;
    }

    private static HttpRequestMessage Pedido(HttpMethod metodo, string rota, string recurso)
    {
        HttpRequestMessage pedido = new(metodo, new Uri(rota, UriKind.Relative));
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, "conta-fernanda-drumond");
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.CpfHeader, PersonasDeTeste.FernandaDrumond.Valor);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.NameHeader, PersonasDeTeste.NomeFernandaDrumond);
        pedido.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.CreateVersion7().ToString("N"));
        pedido.Headers.TryAddWithoutValidation("Accept", $"application/vnd.uniplus.{recurso}.v1+json");
        return pedido;
    }

    private static async Task ConferirAsync(HttpResponseMessage resposta, HttpStatusCode esperado)
    {
        if (resposta.StatusCode != esperado)
        {
            throw new InvalidOperationException($"Inscrição recusada ({resposta.StatusCode}): {await resposta.Content.ReadAsStringAsync()}");
        }
    }
}
