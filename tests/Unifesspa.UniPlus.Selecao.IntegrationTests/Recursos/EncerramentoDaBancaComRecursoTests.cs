namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using System.Net;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Monolito.Persistencia;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ParecerDosDocumentos;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos.EncerramentoDaBancaPelaRota;

/// <summary>A banca com recurso por julgar ou documento por reexaminar não se encerra.</summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class EncerramentoDaBancaComRecursoTests(CascadingFixture fixture)
{
    [Fact(DisplayName = "Uma só recusa diz a pessoa sem resultado, o julgamento sem decisão e o reexame sem conclusão")]
    public async Task Encerrar_ComAsTresPendencias_DizCadaUma()
    {
        await using ParecerPelaRotaDeTeste parecer = await ParecerPelaRotaDeTeste.CriarAsync(fixture);
        CadastroParaParecer comParecer = await ReexamePelaRotaDeTeste.ComParecerAsync(parecer);
        await parecer.NovoCadastroAsync(parecer.Designacao);
        await JulgamentoComRecursoNoBanco.GravarAsync(
            fixture.Factory.Services, parecer.Leitura.Cenario.Designacoes, PersonasDeTeste.FernandaDrumond,
            DateTimeOffset.UtcNow.AddHours(-1), parecer.Leitura.Cenario.Banca.BancaId);
        await RecursoComReenvioDeTeste.GravarAsync(fixture, parecer, comParecer);

        using HttpResponseMessage resposta = await EncerrarAsync(fixture, parecer.Leitura.Rota("encerramento"));

        await ExigirPendenciaAsync(resposta,
            "A banca ainda tem 1 pessoa sem resultado, 1 julgamento de recurso sem decisão e 1 reexame de recurso sem conclusão.");
    }

    [Fact(DisplayName = "O documento reenviado impede o encerramento mesmo com o prazo do recurso ainda aberto")]
    public async Task Encerrar_ComReexameEPrazoAberto_Recusa()
    {
        await using ParecerPelaRotaDeTeste parecer = await ParecerPelaRotaDeTeste.CriarAsync(fixture);
        CadastroParaParecer cadastro = await ReexamePelaRotaDeTeste.ComParecerAsync(parecer);
        await RecursoComReenvioDeTeste.GravarAsync(fixture, parecer, cadastro, prazoEncerrado: false);

        using HttpResponseMessage resposta = await EncerrarAsync(fixture, parecer.Leitura.Rota("encerramento"));

        await ExigirPendenciaAsync(resposta, "A banca ainda tem 1 reexame de recurso sem conclusão.");
    }

    [Fact(DisplayName = "O documento reenviado de inscrição cancelada não impede o encerramento")]
    public async Task Encerrar_ComReexameDeInscricaoCancelada_Encerra()
    {
        await using ParecerPelaRotaDeTeste parecer = await ParecerPelaRotaDeTeste.CriarAsync(fixture);
        CadastroParaParecer cadastro = await ReexamePelaRotaDeTeste.ComParecerAsync(parecer);
        await RecursoComReenvioDeTeste.GravarAsync(fixture, parecer, cadastro);
        await CancelarAsync(cadastro.InscricaoId);

        using HttpResponseMessage resposta = await EncerrarAsync(fixture, parecer.Leitura.Rota("encerramento"));

        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
    }

    // Direto no registro: o cadastro de teste não tem o CPF cifrado que o cancelamento pela inscrição lê.
    private async Task CancelarAsync(Guid inscricaoId)
    {
        await using MonolitoDbContext banco = AssuncaoPelaRotaDeTeste.CriarContexto(fixture);
        DateTimeOffset agora = DateTimeOffset.UtcNow;
        (await banco.Inscricoes.Where(inscricao => inscricao.Id == inscricaoId).ExecuteUpdateAsync(colunas => colunas
            .SetProperty(static inscricao => inscricao.Situacao, SituacaoInscricao.Cancelada)
            .SetProperty(static inscricao => inscricao.CanceladaEm, agora)
            .SetProperty(static inscricao => inscricao.CanceladaPor, "conta-de-teste")
            .SetProperty(static inscricao => inscricao.MotivoDoCancelamento, "Desistência"))).Should().Be(1);
    }
}
