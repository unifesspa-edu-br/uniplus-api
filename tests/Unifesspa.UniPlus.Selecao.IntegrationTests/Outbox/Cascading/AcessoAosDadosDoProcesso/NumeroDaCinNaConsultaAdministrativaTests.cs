namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.AcessoAosDadosDoProcesso;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Testes.Compartilhado;

[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCascading")]
public sealed class NumeroDaCinNaConsultaAdministrativaTests(CascadingFixture fixture) : IAsyncLifetime
{
    private readonly ConcessoesDasPersonas _concessoes = new(fixture);
    private readonly RequisicoesAutenticadas _http = new(fixture);
    private readonly SemeadorDoCenarioDeAcesso _cenarios = new(fixture);

    public Task InitializeAsync() => _concessoes.RemoverDeTodasAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact(DisplayName = "A unidade consulta o número da CIN com a máscara de CPF, sem o número completo")]
    public async Task Detalhe_Cin_ExibeSomenteNumeroMascarado()
    {
        CenarioDeAcessoAosDados cenario = await _cenarios.SemearAsync(nameof(Detalhe_Cin_ExibeSomenteNumeroMascarado), comCin: true);
        await _concessoes.ConcederAsync(PersonasDoAcesso.Leandro, cenario.Processo.UnidadeId,
            PermissaoSelecao.InscricoesConsultar, PermissaoSelecao.DadosIdentificadoresConsultar);
        using HttpResponseMessage resposta = await _http.GetAsync(PersonasDoAcesso.Leandro, cenario.RotaDoDetalhe(cenario.InscricaoDeErick));
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, corpo);
        ConferirCin(corpo);
    }

    private static void ConferirCin(string corpo)
    {
        Cpf cpf = Cpf.Criar(PersonasDeTeste.Candidatas.Single(static c => c.Nome.StartsWith("Erick", StringComparison.Ordinal)).Cpf).Value!;
        using JsonDocument json = JsonDocument.Parse(corpo);
        JsonElement cin = json.RootElement.GetProperty("secoes").EnumerateArray()
            .SelectMany(static s => s.GetProperty("itens").EnumerateArray())
            .Single(static i => i.GetProperty("dadoCodigo").GetString() == "CIN_NUMERO");
        cin.GetProperty("valor").GetString().Should().Be(cpf.Mascarado);
        cin.GetProperty("componente").GetProperty("codigo").GetString().Should().Be("CPF");
        cin.GetProperty("podeRevelar").GetBoolean().Should().BeFalse();
        corpo.Should().NotContain(cpf.Valor).And.NotContain(cpf.Formatado);
    }
}
