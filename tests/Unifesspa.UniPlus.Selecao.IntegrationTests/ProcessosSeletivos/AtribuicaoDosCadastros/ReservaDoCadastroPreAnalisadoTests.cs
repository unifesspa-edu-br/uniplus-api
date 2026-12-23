namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.PreAnalise;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using static LeituraPelaRotaDeTeste;

/// <summary>O cadastro pré-analisado, na banca de análise, fica para quem fez a pré-análise.</summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class ReservaDoCadastroPreAnalisadoTests(CascadingFixture fixture)
{
    private const string NomeDeQuemPreAnalisou = "Integrante de teste";

    [Fact]
    public async Task Assumir_PreAnaliseConcluidaPorOutraPessoa_RecusaComoReservado()
    {
        await using AssuncaoPelaRotaDeTeste pessoa = await AssuncaoPelaRotaDeTeste.CriarAsync(fixture, comPreAnalise: true);
        await pessoa.HabilitarPessoaAsync();
        PessoaDaBanca quemPreAnalisou = new(TestAuthHandler.DefaultIssuer, $"pre.analise.ficticia.{Guid.NewGuid():N}");
        await pessoa.Cenario.DesignarAsync(quemPreAnalisou);
        Guid daAnalise = await ConcluirAPreAnaliseAsync(pessoa.Cenario, quemPreAnalisou);

        using HttpResponseMessage resposta = await pessoa.AssumirAsync(pessoa.Rota(daAnalise));

        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.Conflict, corpo);
        corpo.Should().Contain("uniplus.selecao.avaliacao.reservada");
        (await pessoa.Cenario.CadastroAsync(daAnalise)).DesignacaoId.Should().BeNull();
    }

    [Fact]
    public async Task Assumir_PreAnaliseConcluidaPorQuemAssume_AssumeEPassaAContarNoLimite()
    {
        await using AssuncaoPelaRotaDeTeste pessoa = await AssuncaoPelaRotaDeTeste.CriarAsync(fixture, limite: 1, comPreAnalise: true);
        DesignacaoNaBanca naAnalise = await pessoa.HabilitarPessoaAsync();
        Guid daAnalise = await ReservarAsync(pessoa.Cenario, naAnalise.Pessoa);

        using HttpResponseMessage resposta = await pessoa.AssumirAsync(pessoa.Rota(daAnalise));
        using HttpResponseMessage alemDoLimite = await pessoa.AssumirAsync(pessoa.Rota(await pessoa.Cenario.NovoCadastroConvocadoAsync()));

        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
        string corpo = await alemDoLimite.Content.ReadAsStringAsync();
        alemDoLimite.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, corpo);
        corpo.Should().Contain("uniplus.selecao.avaliacao.limite_atingido");
    }

    [Fact]
    public async Task Atribuir_CadastroReservado_APresidenciaPassaAOutraPessoaComJustificativa()
    {
        await using LeituraPelaRotaDeTeste leitura = await CriarLeituraAsync();
        await leitura.HabilitarAsync(FuncaoNaBanca.Presidencia);
        Guid daAnalise = await ReservarAsync(leitura.Cenario, (await leitura.DesignarOutraAsync()).Pessoa);
        (await ListadoAsync(leitura, daAnalise)).GetProperty("reservado").GetBoolean().Should().BeTrue();
        await using AtribuicaoPelaRotaDeTeste atribuicao = new(leitura.Pessoa, await leitura.DesignarOutraAsync());

        using HttpResponseMessage resposta = await atribuicao.AtribuirAsync(daAnalise);

        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
        (await leitura.Cenario.AtribuicoesAsync(daAnalise)).Should().ContainSingle()
            .Which.DesignacaoId.Should().Be(atribuicao.Destino.Id);
    }

    [Theory]
    [InlineData(FuncaoNaBanca.Presidencia)]
    [InlineData(FuncaoNaBanca.VicePresidencia)]
    public async Task Ler_CadastroReservado_QuemConduzVeAQuemNaListaENoDetalhe(FuncaoNaBanca funcao)
    {
        await using LeituraPelaRotaDeTeste leitura = await CriarLeituraAsync();
        await leitura.HabilitarAsync(funcao);
        DesignacaoNaBanca quem = await leitura.DesignarOutraAsync(NomeDeQuemPreAnalisou);
        Guid daAnalise = await ReservarAsync(leitura.Cenario, quem.Pessoa);

        JsonElement daLista = await ListadoAsync(leitura, daAnalise);
        JsonElement detalhe = await leitura.CorpoAsync(Cadastro(daAnalise), "cadastro-da-banca-aberto");

        ConferirReservadoA(daLista, quem);
        Reserva(detalhe).Should().Be(Reserva(daLista));
        detalhe.GetProperty("reservadoA").GetRawText().Should().Be(daLista.GetProperty("reservadoA").GetRawText());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Ler_CadastroReservado_QuemSoAvaliaVeAQuemNaListaENaoAbreODetalhe(bool aMim)
    {
        await using LeituraPelaRotaDeTeste leitura = await CriarLeituraAsync();
        DesignacaoNaBanca minha = await leitura.HabilitarAsync();
        DesignacaoNaBanca quem = aMim ? minha : await leitura.DesignarOutraAsync(NomeDeQuemPreAnalisou);
        Guid daAnalise = await ReservarAsync(leitura.Cenario, quem.Pessoa);

        JsonElement daLista = await ListadoAsync(leitura, daAnalise);
        using HttpResponseMessage detalhe = await leitura.ObterAsync(Cadastro(daAnalise));

        ConferirReservadoA(daLista, quem, aMim);
        detalhe.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    private async Task<LeituraPelaRotaDeTeste> CriarLeituraAsync() =>
        new(fixture, await AssuncaoPelaRotaDeTeste.CriarAsync(fixture, comPreAnalise: true));

    private static async Task<JsonElement> ListadoAsync(LeituraPelaRotaDeTeste leitura, Guid cadastro) =>
        (await leitura.CorpoAsync(Lista, "cadastro-da-banca")).EnumerateArray()
            .Single(item => item.GetProperty("avaliacaoId").GetGuid() == cadastro);

    private static (bool Reservado, bool AMim) Reserva(JsonElement cadastro) =>
        (cadastro.GetProperty("reservado").GetBoolean(), cadastro.GetProperty("reservadoAMim").GetBoolean());

    private static void ConferirReservadoA(JsonElement cadastro, DesignacaoNaBanca quem, bool aMim = false)
    {
        Reserva(cadastro).Should().Be((true, aMim));
        JsonElement reservadoA = cadastro.GetProperty("reservadoA").EnumerateArray().Should().ContainSingle().Subject;
        reservadoA.GetProperty("designacaoId").GetGuid().Should().Be(quem.Id);
        reservadoA.GetProperty("nome").GetString().Should().Be(quem.Pessoa.Nome);
    }

    // A convocação nasce no Ingresso, que o detalhe consulta, com o prazo de envio em data já passada: é quando a banca de análise
    // assume e atribui.
    private static async Task<Guid> ReservarAsync(CenarioDeCadastrosDaBanca cenario, PessoaDaBanca quem)
    {
        Guid daAnalise = await cenario.NovoCadastroConvocadoAsync();
        VinculosDaBanca preAnalise = await cenario.Designacoes.BancaDaEtapaAsync(TipoDeBanca.PreAnaliseDocumental);
        await RegistrarConclusaoAsync(cenario, await cenario.EncaminharTambemAsync(daAnalise, preAnalise.BancaId), quem);
        return daAnalise;
    }

    private static async Task<Guid> ConcluirAPreAnaliseAsync(CenarioDeCadastrosDaBanca cenario, PessoaDaBanca quem)
    {
        (Guid daAnalise, Guid daPreAnalise) = await cenario.NovaConvocacaoNasDuasBancasAsync();
        await RegistrarConclusaoAsync(cenario, daPreAnalise, quem);
        return daAnalise;
    }

    // A conclusão é gravada pelo domínio, sem a cifra: a reserva só lê quem a registrou.
    private static async Task RegistrarConclusaoAsync(CenarioDeCadastrosDaBanca cenario, Guid daPreAnalise, PessoaDaBanca quem)
    {
        VinculosDaBanca preAnalise = await cenario.Designacoes.BancaDaEtapaAsync(TipoDeBanca.PreAnaliseDocumental);
        // Cada designação guarda a sua cópia da pessoa: o mesmo objeto em duas quebra a gravação.
        DesignacaoNaBanca naPreAnalise = await cenario.Designacoes.DesignarAsync(
            preAnalise, new(quem.Emissor, quem.ContaId), FuncaoNaBanca.Integrante);
        AvaliacaoDaConvocacao avaliacao = await cenario.Designacoes.Contexto.AvaliacoesDaConvocacao
            .SingleAsync(cadastro => cadastro.Id == daPreAnalise);
        cenario.Designacoes.Contexto.Add(avaliacao.Assumir(naPreAnalise, DateTimeOffset.UtcNow).Value!);
        await cenario.Designacoes.Contexto.SaveChangesAsync();
        ConclusaoCifrada cifrada = new(Guid.CreateVersion7(), ConteudoCifradoDasMarcacoes.Reidratar([1]), null, [], []);
        cenario.Designacoes.Contexto.Add(
            avaliacao.ConcluirPreAnalise(naPreAnalise, cifrada, [Guid.CreateVersion7()], null, DateTimeOffset.UtcNow).Value!);
        await cenario.Designacoes.Contexto.SaveChangesAsync();
    }
}
