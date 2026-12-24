namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.VotacaoNasBancas;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;

/// <summary>Nem as respostas nem o registro de acesso ligam um voto a quem o deu.</summary>
[Collection(CascadingCollection.Name)]
public sealed class VotoPorPessoaNaoApareceTests(CascadingFixture fixture)
{
    private const string DaPresidencia = "Observação fictícia da presidência.";
    private const string DoIntegrante = "Observação fictícia do integrante.";

    private static readonly string[] CamposDoVoto = ["sentido", "observacao", "marcacoes", "voto", "meuVoto"];

    [Fact]
    public async Task Decidida_CadaPessoaSoRecebeOProprioVoto()
    {
        await using VotacaoPelaRotaDeTeste banca = await VotacaoPelaRotaDeTeste.CriarAsync(fixture);
        CadastroEmVotacao cadastro = await DecidirAsync(banca);

        await ConferirSoOProprioVotoAsync(banca.Integrante, DoIntegrante, cadastro);
        await ConferirSoOProprioVotoAsync(banca.Presidencia, DaPresidencia, cadastro);
        await ConferirSoOProprioVotoAsync(banca.Vice, propria: null, cadastro);

        ConferirRegistroDeAcesso(banca.Integrante, banca.Presidencia, banca.Vice);
    }

    [Fact]
    public async Task Concluida_NenhumaConsultaDizQuemDeuCadaVoto()
    {
        await using VotacaoPelaRotaDeTeste banca = await VotacaoPelaRotaDeTeste.CriarAsync(fixture);
        // O motivo do parecer do cenário é desfavorável: os dois votos são desfavoráveis.
        CadastroEmVotacao cadastro = await DecidirAsync(banca, daPresidencia: "DESFAVORAVEL");
        await RegistrarParecerAsync(banca, cadastro);

        JsonElement[] respostas = await ConsultarTudoDaBancaAsync(banca, cadastro);

        JsonElement[] dePessoas = [.. respostas.SelectMany(Objetos).Where(IdentificaPessoa)];
        dePessoas.Should().NotBeEmpty();
        dePessoas.SelectMany(Campos).Intersect(CamposDoVoto).Should().BeEmpty();
        respostas.SelectMany(Campos).Should().NotContain("votou");
    }

    private static async Task ConferirSoOProprioVotoAsync(LeituraPelaRotaDeTeste quem, string? propria, CadastroEmVotacao cadastro)
    {
        JsonElement[] respostas = await ConsultarTudoAsync(quem, cadastro);

        // Observação como valor de um campo é voto atribuível a alguém; a lista sem autoria só tem itens.
        string[] emCampos = [.. respostas.SelectMany(ObservacoesEmCampos)];
        emCampos.Where(texto => texto != propria).Should().BeEmpty();
        emCampos.Length.Should().BeGreaterThanOrEqualTo(propria is null ? 0 : 1);
    }

    private static async Task<CadastroEmVotacao> DecidirAsync(VotacaoPelaRotaDeTeste banca, string daPresidencia = "FAVORAVEL")
    {
        CadastroEmVotacao cadastro = await banca.NovoCadastroAsync();
        await VotarAsync(banca, banca.Integrante, cadastro, "DESFAVORAVEL", DoIntegrante);
        await VotarAsync(banca, banca.Presidencia, cadastro, daPresidencia, DaPresidencia);
        using HttpResponseMessage encerramento = await banca.EncerrarAsync(banca.Presidencia, cadastro);
        encerramento.StatusCode.Should().Be(HttpStatusCode.Created, await encerramento.Content.ReadAsStringAsync());
        return cadastro;
    }

    private static async Task RegistrarParecerAsync(VotacaoPelaRotaDeTeste banca, CadastroEmVotacao cadastro)
    {
        using HttpResponseMessage parecer = await banca.RegistrarParecerAsync(
            banca.Presidencia, cadastro, await VotacaoPelaRotaDeTeste.ETagAsync(banca.Presidencia, cadastro));
        parecer.StatusCode.Should().Be(HttpStatusCode.Created, await parecer.Content.ReadAsStringAsync());
    }

    private static async Task<JsonElement[]> ConsultarTudoAsync(LeituraPelaRotaDeTeste quem, CadastroEmVotacao cadastro) =>
    [
        await VotacaoPelaRotaDeTeste.ConsultarAsync(quem, cadastro),
        await quem.CorpoAsync(LeituraPelaRotaDeTeste.Cadastro(cadastro.AvaliacaoId), "cadastro-da-banca-aberto"),
        await quem.CorpoAsync(LeituraPelaRotaDeTeste.Lista, "cadastro-da-banca"),
    ];

    private static async Task<JsonElement[]> ConsultarTudoDaBancaAsync(VotacaoPelaRotaDeTeste banca, CadastroEmVotacao cadastro) =>
    [
        .. await ConsultarTudoAsync(banca.Integrante, cadastro),
        .. await ConsultarTudoAsync(banca.Presidencia, cadastro),
        .. await ConsultarTudoAsync(banca.Vice, cadastro),
    ];

    private static bool IdentificaPessoa(JsonElement objeto) =>
        objeto.TryGetProperty("lugarId", out _) || objeto.TryGetProperty("designacaoId", out _);

    private static IEnumerable<JsonElement> Objetos(JsonElement elemento) => elemento.ValueKind switch
    {
        JsonValueKind.Object => elemento.EnumerateObject().SelectMany(static campo => Objetos(campo.Value)).Prepend(elemento),
        JsonValueKind.Array => elemento.EnumerateArray().SelectMany(Objetos),
        _ => [],
    };

    private static IEnumerable<string> Campos(JsonElement elemento) =>
        Objetos(elemento).SelectMany(static objeto => objeto.EnumerateObject()).Select(static campo => campo.Name);

    private void ConferirRegistroDeAcesso(params LeituraPelaRotaDeTeste[] pessoas)
    {
        string[] contas = [.. pessoas.Select(static quem => quem.Pessoa.Conta)];
        RegistroDecisaoAcesso[] registros =
        [
            .. fixture.Factory.Services.GetRequiredService<RegistroDeDecisoesDeTeste>().Registrados
                .Where(registro => contas.Contains(registro.AtorContaId)),
        ];

        registros.Should().NotBeEmpty();
        JsonSerializer.Serialize(registros).Should().NotContainAny("Observa", "FAVORAVEL");
    }

    private static async Task VotarAsync(
        VotacaoPelaRotaDeTeste banca, LeituraPelaRotaDeTeste quem, CadastroEmVotacao cadastro, string sentido, string observacao)
    {
        using HttpResponseMessage resposta = await banca.VotarAsync(
            quem, cadastro, await VotacaoPelaRotaDeTeste.ETagAsync(quem, cadastro), sentido, observacao: observacao);
        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
    }

    private static IEnumerable<string> ObservacoesEmCampos(JsonElement elemento) => elemento.ValueKind switch
    {
        JsonValueKind.Object => elemento.EnumerateObject().SelectMany(static campo =>
            campo.Value.ValueKind == JsonValueKind.String && campo.Value.GetString() is DaPresidencia or DoIntegrante
                ? [campo.Value.GetString()!]
                : ObservacoesEmCampos(campo.Value)),
        JsonValueKind.Array => elemento.EnumerateArray().SelectMany(ObservacoesEmCampos),
        _ => [],
    };
}
