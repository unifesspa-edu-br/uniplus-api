namespace Unifesspa.UniPlus.Autorizacao.IntegrationTests.FilasDeAcesso;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Autorizacao.Domain.Entities;
using Unifesspa.UniPlus.Autorizacao.Domain.Enums;
using Unifesspa.UniPlus.Autorizacao.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.Autorizacao.IntegrationTests.Paginacao;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;

[Collection(AutorizacaoTotaisVaziasEndpointCollection.Name)]
public sealed class TotaisComAceitePendenteEndpointTests(AutorizacaoEndpointFixture fixture)
{
    [Fact(DisplayName = "Aceite pendente bloqueia a listagem e deixa nulo o total da fila")]
    public async Task Totais_AceitePendente_NaoExibeFilaDoGestor()
    {
        ApoioDosCursoresDeAutorizacao apoio = new(fixture);
        using HttpClient gestor = await apoio.ClienteDeGovernancaAsync("totais.aceite.pendente", TipoDeGovernanca.GestorDeAcessos);
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        await ConferirComTermoExigidoAsync(banco, gestor, apoio);
    }

    private static async Task ConferirComTermoExigidoAsync(UniPlusDbContext banco, HttpClient gestor, ApoioDosCursoresDeAutorizacao apoio)
    {
        TermoDeConfidencialidade anterior = await banco.Set<TermoDeConfidencialidade>().AsNoTracking().SingleAsync();
        Guid versao = Guid.NewGuid();
        try
        {
            await PublicarTermoAsync(banco, versao);
            await ConferirBloqueioAsync(gestor);
        }
        finally
        {
            await RestaurarTermoAsync(banco, anterior, versao);
            await apoio.RemoverSemeadosAsync();
        }
    }

    private static async Task PublicarTermoAsync(UniPlusDbContext banco, Guid versao)
    {
        await banco.Database.ExecuteSqlRawAsync(
            """
            INSERT INTO autorizacao.versoes_do_termo
              (id, termo_id, numero, texto, resumo, ato, exige_novo_aceite, autor_emissor, autor_conta_id, publicada_em)
            SELECT {0}, id, (SELECT COALESCE(MAX(numero), 0) + 1 FROM autorizacao.versoes_do_termo),
              repeat('t', 200), repeat('a', 64), 'Ato de teste', true, {1}, 'autor.teste', now()
            FROM autorizacao.termos_de_responsabilidade
            """, versao, TestAuthHandler.DefaultIssuer);
        await banco.Database.ExecuteSqlRawAsync(
            "UPDATE autorizacao.termos_de_responsabilidade SET versao_vigente_id = {0}, ultimo_numero = (SELECT numero FROM autorizacao.versoes_do_termo WHERE id = {0}), numero_da_versao_exigida = (SELECT numero FROM autorizacao.versoes_do_termo WHERE id = {0})", versao);
    }

    private static async Task ConferirBloqueioAsync(HttpClient gestor)
    {
        using HttpResponseMessage listagem = await gestor.GetAsync(new Uri("/api/autorizacao/pedidos-de-concessao?fila=gestor", UriKind.Relative));
        string recusa = await listagem.Content.ReadAsStringAsync();
        listagem.StatusCode.Should().Be(HttpStatusCode.Forbidden, recusa);
        recusa.Should().Contain("uniplus.auth.aceite_do_termo_de_confidencialidade_pendente");
        using HttpResponseMessage resposta = await gestor.GetAsync(new Uri("/api/autorizacao/filas-de-acesso/totais", UriKind.Relative));
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, corpo);
        using JsonDocument totais = JsonDocument.Parse(corpo);
        totais.RootElement.GetProperty("gestaoDeAcessos").ValueKind.Should().Be(JsonValueKind.Null);
    }

    private static async Task RestaurarTermoAsync(UniPlusDbContext banco, TermoDeConfidencialidade anterior, Guid versao)
    {
        await banco.Database.ExecuteSqlRawAsync(
            "UPDATE autorizacao.termos_de_responsabilidade SET versao_vigente_id = {0}, ultimo_numero = {1}, numero_da_versao_exigida = {2}",
            anterior.VersaoVigenteId is { } id ? id : DBNull.Value, anterior.UltimoNumero, anterior.NumeroDaVersaoExigida);
        await banco.Database.ExecuteSqlRawAsync("DELETE FROM autorizacao.versoes_do_termo WHERE id = {0}", versao);
    }
}
