namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Migrations.RetratoDeAtualizacao;

using System.Net;
using System.Text.Json;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos;
using Unifesspa.UniPlus.Testes.Compartilhado;

internal static class ImportaEPublicaOsProcessos
{
    private const string Conta = "conta-ficticia-retrato";

    internal static async Task<(Guid Psr, Guid Medicina)> ExecutarAsync(IServiceProvider servicos, ClienteDoRascunhoDeTeste cliente, TimeProvider relogio)
    {
        string pasta = Environment.GetEnvironmentVariable("UNIPLUS_JSON_DOS_PROCESSOS")
            ?? throw new InvalidOperationException("Informe UNIPLUS_JSON_DOS_PROCESSOS.");
        return (await ImportarAsync(servicos, cliente, relogio, Path.Combine(pasta, "psr-2027.configuracao.json")),
            await ImportarAsync(servicos, cliente, relogio, Path.Combine(pasta, "medicina-2027.configuracao.json")));
    }

    internal static string ContaDaPublicacao => Conta;

    private static async Task<Guid> ImportarAsync(IServiceProvider servicos, ClienteDoRascunhoDeTeste cliente, TimeProvider relogio, string caminho)
    {
        string documento = await File.ReadAllTextAsync(caminho);
        Guid identificadorDoRascunho = await cliente.CriarComDocumentoAsync(Conta, documento);
        Guid edital = await ConfirmarEditalAsync(servicos, relogio, identificadorDoRascunho);
        using HttpResponseMessage resposta = await cliente.EnviarAsync(Conta, HttpMethod.Post,
            $"{ClienteDoRascunhoDeTeste.Rota}/{identificadorDoRascunho}/publicacao", CorpoDaPublicacao(edital), "\"1\"", Guid.CreateVersion7().ToString("N"));
        if (resposta.StatusCode != HttpStatusCode.Created)
        {
            throw new InvalidOperationException($"Publicação de {Path.GetFileName(caminho)} recusada ({resposta.StatusCode}): {await resposta.Content.ReadAsStringAsync()}");
        }
        return identificadorDoRascunho;
    }

    private static async Task<Guid> ConfirmarEditalAsync(IServiceProvider servicos, TimeProvider relogio, Guid identificadorDoRascunho)
    {
        await using AsyncServiceScope escopo = servicos.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        DocumentoAPublicar documento = DocumentoAPublicar.IniciarPendente(identificadorDoRascunho, FinalidadeDoDocumento.DocumentoDoEdital,
            "edital.pdf", TiposDeMidiaDeArquivo.Pdf, relogio, TimeSpan.FromMinutes(15)).Value!;
        if (!new DocumentoAPublicarConfirmadoDeTeste(documento).Confirmar(1024, new string('a', 64), relogio).IsSuccess)
        {
            throw new InvalidOperationException("Não foi possível confirmar o edital fictício.");
        }
        banco.DocumentosAPublicar.Add(documento);
        await banco.SaveChangesAsync();
        return documento.Id;
    }

    private static string CorpoDaPublicacao(Guid edital) => JsonSerializer.Serialize(new
    {
        numero = "001/2027",
        documentoEditalId = edital,
        ato = new { orgao = "CEPS", serie = "EDITAL", ano = 2026, dataDoAto = "2026-12-16",
            assinante = PersonasDeTeste.NomeKevinCarvalho, tipoAtoCodigo = "EDITAL_ABERTURA" },
    });
}
