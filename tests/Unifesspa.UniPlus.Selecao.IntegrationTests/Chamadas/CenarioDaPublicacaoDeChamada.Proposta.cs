namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Chamadas;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Npgsql;

using Unifesspa.UniPlus.Autorizacao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Ingresso.Domain.Entities;
using Unifesspa.UniPlus.Ingresso.Domain.Enums;
using Unifesspa.UniPlus.Ingresso.Domain.ValueObjects;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Contracts;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

/// <summary>O caminho de quem publica pela proposta e o que o teste grava ou retira por fora da rota.</summary>
internal sealed partial class CenarioDaPublicacaoDeChamada
{
    /// <summary>O cenário em que as duas inscrições ocupam vaga, a primeira na frente, no resultado definitivo.</summary>
    public static async Task<CenarioDaPublicacaoDeChamada> CriarComResultadoAsync(
        CascadingFixture fixture, string nome, IReadOnlyList<BancaRequerida>? bancasDaFase = null)
    {
        ResultadoDefinitivoDeTeste resultado = new();
        CenarioDaPublicacaoDeChamada cenario = await CriarAsync(fixture, nome, resultado, bancasDaFase: bancasDaFase);
        cenario.Resultado = resultado;
        cenario.PublicarResultado(cenario.PrimeiraInscricaoId, cenario.SegundaInscricaoId);
        return cenario;
    }

    /// <summary>Publica, em outro ato, o resultado em que as inscrições ocupam vaga na ordem informada.</summary>
    public Guid PublicarResultado(params Guid[] inscricoes)
    {
        Guid ato = Guid.CreateVersion7();
        Resultado!.Publicar(ato, _ofertaCursoId, _modalidadeCodigo, inscricoes);
        return ato;
    }

    /// <summary>O pedido completo da chamada, com o ato de convocação e o documento que o cenário já enviou.</summary>
    public object Pedido(int numero, string? resumoDaProposta, object? ato = null) => new
    {
        numero,
        inicioDoEnvio = Agora.AddDays(20),
        fimDoEnvio = Agora.AddDays(25),
        resumoDaProposta,
        ato = ato ?? ConvocacaoDoCenario.Ato(Convocacao.DocumentoId),
    };

    /// <summary>O resumo que a consulta da proposta devolve para a chamada, como quem publica o obtém.</summary>
    public async Task<string> ResumoAsync(int numero = 1)
    {
        using HttpResponseMessage resposta = await ConsultarAsync($"/proposta?numero={numero}");
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        return (await resposta.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("resumoDaProposta").GetString()!;
    }

    /// <summary>Consulta a proposta, publica a lista consultada e devolve a chamada criada.</summary>
    public async Task<Guid> PublicarConsultadaAsync(int numero = 1)
    {
        using HttpResponseMessage publicada = await PublicarAsync(Pedido(numero, await ResumoAsync(numero)));
        publicada.StatusCode.Should().Be(HttpStatusCode.Created, await publicada.Content.ReadAsStringAsync());
        return (await publicada.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
    }

    /// <summary>
    /// Grava direto a chamada posterior à primeira, que a publicação ainda não monta por depender da lista de espera.
    /// </summary>
    public async Task<Guid> SemearChamadaAsync(int numero, Guid inscricaoId)
    {
        await using AsyncServiceScope escopo = _host.Services.CreateAsyncScope();
        FaseNaVersaoVigente fase = (await escopo.ServiceProvider.GetRequiredService<IFaseNaVersaoVigente>()
            .LerAsync(Publicado.ProcessoId, FaseId, Agora)).Value!;
        Chamada chamada = ChamadaSemeada(numero, fase);
        Convocar(chamada, fase, inscricaoId);
        UniPlusDbContext contexto = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        contexto.Add(chamada);
        await contexto.SaveChangesAsync();
        return chamada.Id;
    }

    private Chamada ChamadaSemeada(int numero, FaseNaVersaoVigente fase) => Chamada.Criar(
        Publicado.ProcessoId, fase.Chave, fase.VersaoConfiguracaoId, numero, Agora.AddDays(20), Agora.AddDays(25), Agora).Value!;

    private void Convocar(Chamada chamada, FaseNaVersaoVigente fase, Guid inscricaoId)
    {
        OfertaNaVersaoVigente oferta = fase.Ofertas.Single(item => item.OfertaCursoId == _ofertaCursoId);
        ModalidadeNaOferta modalidade = oferta.Modalidades.Single(item => item.Codigo == _modalidadeCodigo);
        chamada.Convocar(
            inscricaoId, 1,
            new GrupoDeVagasDeOrigem(
                _ofertaCursoId, oferta.Oferta, new ModalidadeDaConvocacao(modalidade.Codigo, modalidade.Nome)),
            TipoDaConvocacao.Vaga);
    }

    /// <summary>Concede à conta, na unidade da fase, um perfil só com as permissões, e devolve a concessão.</summary>
    public Task<Guid> ConcederNaUnidadeDaFaseAsync(string conta, params string[] permissoes) =>
        ConcessoesDeTeste.ConcederPermissoesNaUnidadeAsync(Servicos, conta, _unidadeDaFaseId, permissoes);

    public async Task RevogarAsync(Guid concessaoId)
    {
        await using AsyncServiceScope escopo = _host.Services.CreateAsyncScope();
        await escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>().Concessoes
            .Where(concessao => concessao.Id == concessaoId)
            .ExecuteDeleteAsync();
    }

    /// <summary>
    /// Outra transação segura o processo como quem o altera, o que faz a publicação esperar depois de passar pelo filtro.
    /// </summary>
    public async Task<NpgsqlConnection> SegurarProcessoParaEscritaAsync()
    {
        NpgsqlConnection conexao = await AbrirConexaoAsync();
        await ExecutarSobreOProcessoAsync(conexao, "BEGIN; SELECT 1 FROM selecao.processos_seletivos WHERE id = @id FOR UPDATE");
        return conexao;
    }
}
