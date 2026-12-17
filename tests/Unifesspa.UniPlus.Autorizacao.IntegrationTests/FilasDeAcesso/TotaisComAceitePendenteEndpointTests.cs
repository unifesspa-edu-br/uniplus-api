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
using Unifesspa.UniPlus.Autorizacao.IntegrationTests.Perfis;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;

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
            await CenarioDaLeituraDoAceite.PublicarAsync(banco, versao, exigeNovoAceite: true);
            await ConferirBloqueioAsync(gestor);
        }
        finally
        {
            await LimparAsync(banco, anterior, versao, apoio);
        }
    }

    private static async Task LimparAsync(UniPlusDbContext banco, TermoDeConfidencialidade anterior, Guid versao, ApoioDosCursoresDeAutorizacao apoio)
    {
        try
        {
            await RestaurarTermoAsync(banco, anterior, versao);
        }
        finally
        {
            await apoio.RemoverSemeadosAsync();
        }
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
        await banco.Set<TermoDeConfidencialidade>()
            .Where(t => t.Id == anterior.Id)
            .ExecuteUpdateAsync(atualizacao => atualizacao
                .SetProperty(t => t.VersaoVigenteId, anterior.VersaoVigenteId)
                .SetProperty(t => t.UltimoNumero, anterior.UltimoNumero)
                .SetProperty(t => t.NumeroDaVersaoExigida, anterior.NumeroDaVersaoExigida));
        await banco.Set<VersaoDoTermoDeConfidencialidade>()
            .Where(v => v.Id == versao)
            .ExecuteDeleteAsync();
    }
}
