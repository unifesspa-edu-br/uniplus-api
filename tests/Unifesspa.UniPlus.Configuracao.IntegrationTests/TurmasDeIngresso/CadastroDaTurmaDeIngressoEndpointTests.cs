namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.TurmasDeIngresso;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.IntegrationTests.Infrastructure;

using static Unifesspa.UniPlus.Configuracao.IntegrationTests.TurmasDeIngresso.ApoioDosEndpointsDeTurmaDeIngresso;

/// <summary>Cadastro da turma de ingresso pelo endpoint: o que é aceito, as recusas de campo e a ordem em que voltam.</summary>
[Collection(ConfiguracaoEndpointCollection.Name)]
public sealed class CadastroDaTurmaDeIngressoEndpointTests
{
    private readonly ApoioDosEndpointsDeTurmaDeIngresso _apoio;

    public CadastroDaTurmaDeIngressoEndpointTests(ConfiguracaoEndpointFixture fixture) => _apoio = new ApoioDosEndpointsDeTurmaDeIngresso(fixture);

    [Fact(DisplayName = "Cadastro válido responde 201 com o identificador, a Location da turma e a turma lida de volta")]
    public async Task Cadastrar_Valido_Responde201()
    {
        Guid ofertaId = await _apoio.CriarOfertaAsync();

        using HttpResponseMessage resposta = await _apoio.CadastrarAsync(ofertaId, Corpo());

        resposta.StatusCode.Should().Be(HttpStatusCode.Created);
        Guid turmaId = await resposta.Content.ReadFromJsonAsync<Guid>();
        resposta.Headers.Location!.ToString().Should().EndWith($"/ofertas-curso/{ofertaId}/turmas/{turmaId}");
        using HttpResponseMessage lida = await _apoio.ObterAsync(ofertaId, turmaId);
        using JsonDocument turma = JsonDocument.Parse(await lida.Content.ReadAsStringAsync());
        turma.RootElement.GetProperty("numero").GetInt32().Should().Be(1);
        turma.RootElement.GetProperty("nome").GetString().Should().Be("Entrada do 1º semestre");
        turma.RootElement.GetProperty("identificadorDoCurriculoNoSistemaAcademico").GetString().Should().Be(Curriculo);
    }

    [Fact(DisplayName = "Os seis campos inválidos voltam juntos em 422, na ordem da tabela")]
    public async Task Cadastrar_SeisCamposInvalidos_422NaOrdem()
    {
        Guid ofertaId = await _apoio.CriarOfertaAsync();

        using HttpResponseMessage resposta = await _apoio.CadastrarAsync(ofertaId, Corpo(numero: 0, nome: "   ", ano: 1999, periodo: 0, vagas: 0, curriculo: new string('9', 51)));

        (int status, _, (string? Campo, string Codigo)[] erros) = await LerRecusaAsync(resposta);
        status.Should().Be(422);
        erros.Should().Equal(
            ("numero", Codigo("numero_fora_do_intervalo")),
            ("nome", "uniplus.validacao.obrigatorio"),
            ("anoDeIngresso", Codigo("ano_de_ingresso_invalido")),
            ("periodoDeIngresso", Codigo("periodo_de_ingresso_fora_do_calendario")),
            ("totalDeVagas", Codigo("total_de_vagas_invalido")),
            ("identificadorDoCurriculoNoSistemaAcademico", Codigo("curriculo_invalido")));
    }

    [Fact(DisplayName = "Campos ausentes são recusados como obrigatórios, um por campo")]
    public async Task Cadastrar_CamposAusentes_Obrigatorios()
    {
        Guid ofertaId = await _apoio.CriarOfertaAsync();

        using HttpResponseMessage resposta = await _apoio.CadastrarAsync(ofertaId, new { });

        (int status, _, (string? Campo, string Codigo)[] erros) = await LerRecusaAsync(resposta);
        status.Should().Be(422);
        erros.Select(static e => e.Campo).Should().Equal(
            "numero", "nome", "anoDeIngresso", "periodoDeIngresso", "totalDeVagas", "identificadorDoCurriculoNoSistemaAcademico");
        erros.Should().OnlyContain(static e => e.Codigo == "uniplus.validacao.obrigatorio");
    }

    [Fact(DisplayName = "Várias recusas: número 100, período 5 e 16 vagas com 15 já usadas dão numero, periodoDeIngresso e totalDeVagas")]
    public async Task Cadastrar_VariasRecusas_ComSomaPelaTabela()
    {
        Guid ofertaId = await _apoio.CriarOfertaAsync(30);
        await _apoio.CadastrarComSucessoAsync(ofertaId, Corpo(numero: 1, nome: "Primeira", vagas: 15));

        using HttpResponseMessage resposta = await _apoio.CadastrarAsync(ofertaId, Corpo(numero: 100, nome: "Segunda", periodo: 5, vagas: 16));

        (_, _, (string? Campo, string Codigo)[] erros) = await LerRecusaAsync(resposta);
        erros.Should().Equal(
            ("numero", Codigo("numero_fora_do_intervalo")),
            ("periodoDeIngresso", Codigo("periodo_de_ingresso_fora_do_calendario")),
            ("totalDeVagas", Codigo("vagas_do_ano_acima_das_autorizadas")));
    }

    [Fact(DisplayName = "Soma do ano acima das vagas anuais é 422 em totalDeVagas; 15 mais 15 é aceito; outro ano não soma")]
    public async Task Cadastrar_SomaDoAno_RecusaSoAcimaDoLimite()
    {
        Guid ofertaId = await _apoio.CriarOfertaAsync(30);
        await _apoio.CadastrarComSucessoAsync(ofertaId, Corpo(numero: 1, nome: "A", vagas: 15));

        using HttpResponseMessage acima = await _apoio.CadastrarAsync(ofertaId, Corpo(numero: 2, nome: "B", vagas: 16));
        Guid exata = await _apoio.CadastrarComSucessoAsync(ofertaId, Corpo(numero: 2, nome: "B", vagas: 15));
        Guid outroAno = await _apoio.CadastrarComSucessoAsync(ofertaId, Corpo(numero: 1, nome: "A", ano: 2028, vagas: 30));

        (int status, _, (string? Campo, string Codigo)[] erros) = await LerRecusaAsync(acima);
        status.Should().Be(422);
        erros.Should().ContainSingle().Which.Should().Be(("totalDeVagas", Codigo("vagas_do_ano_acima_das_autorizadas")));
        exata.Should().NotBeEmpty();
        outroAno.Should().NotBeEmpty();
    }

    [Fact(DisplayName = "Oferta sem vagas anuais não tem limite; com zero, nenhuma turma cabe")]
    public async Task Cadastrar_VagasAnuaisNulasOuZero()
    {
        Guid semLimite = await _apoio.CriarOfertaAsync(null);
        Guid zerada = await _apoio.CriarOfertaAsync(0);

        Guid turma = await _apoio.CadastrarComSucessoAsync(semLimite, Corpo(vagas: 999));
        using HttpResponseMessage recusada = await _apoio.CadastrarAsync(zerada, Corpo(vagas: 1));

        turma.Should().NotBeEmpty();
        (_, _, (string? Campo, string Codigo)[] erros) = await LerRecusaAsync(recusada);
        erros.Should().ContainSingle().Which.Should().Be(("totalDeVagas", Codigo("vagas_do_ano_acima_das_autorizadas")));
    }

    [Fact(DisplayName = "Nome repetido no mesmo ano e período, sem diferenciar caixa e acento, é 409; outro período e outro ano são aceitos")]
    public async Task Cadastrar_NomeRepetido_409()
    {
        Guid ofertaId = await _apoio.CriarOfertaAsync(null);
        await _apoio.CadastrarComSucessoAsync(ofertaId, Corpo(numero: 1, nome: "Entrada do 1º semestre"));

        await ConferirNomeEmUsoAsync(ofertaId, "entrada do 1º SEMESTRE");
        await ConferirNomeEmUsoAsync(ofertaId, "Èntrada dó 1º semestre");
        Guid outroPeriodo = await _apoio.CadastrarComSucessoAsync(ofertaId, Corpo(numero: 2, nome: "Entrada do 1º semestre", periodo: 4));
        Guid outroAno = await _apoio.CadastrarComSucessoAsync(ofertaId, Corpo(numero: 1, nome: "Entrada do 1º semestre", ano: 2028));

        outroPeriodo.Should().NotBeEmpty();
        outroAno.Should().NotBeEmpty();
    }

    private async Task ConferirNomeEmUsoAsync(Guid ofertaId, string nome)
    {
        using HttpResponseMessage recusa = await _apoio.CadastrarAsync(ofertaId, Corpo(numero: 2, nome: nome));

        (int status, _, (string? Campo, string Codigo)[] erros) = await LerRecusaAsync(recusa);
        status.Should().Be(409);
        erros.Should().ContainSingle().Which.Should().Be(("nome", Codigo("nome_ja_em_uso_no_periodo")));
    }

    [Fact(DisplayName = "Número repetido no mesmo ano é 409 em numero; em outro ano é aceito")]
    public async Task Cadastrar_NumeroRepetido_409()
    {
        Guid ofertaId = await _apoio.CriarOfertaAsync(null);
        await _apoio.CadastrarComSucessoAsync(ofertaId, Corpo(numero: 1, nome: "A"));

        using HttpResponseMessage repetido = await _apoio.CadastrarAsync(ofertaId, Corpo(numero: 1, nome: "B", periodo: 4));
        Guid outroAno = await _apoio.CadastrarComSucessoAsync(ofertaId, Corpo(numero: 1, nome: "B", ano: 2028));

        (int status, _, (string? Campo, string Codigo)[] erros) = await LerRecusaAsync(repetido);
        status.Should().Be(409);
        erros.Should().ContainSingle().Which.Should().Be(("numero", Codigo("numero_ja_em_uso_no_ano")));
        outroAno.Should().NotBeEmpty();
    }

    [Fact(DisplayName = "Número e nome repetidos juntos voltam os dois conflitos, número primeiro")]
    public async Task Cadastrar_NumeroENomeRepetidos_OsDois()
    {
        Guid ofertaId = await _apoio.CriarOfertaAsync(null);
        await _apoio.CadastrarComSucessoAsync(ofertaId, Corpo());

        using HttpResponseMessage resposta = await _apoio.CadastrarAsync(ofertaId, Corpo());

        (int status, _, (string? Campo, string Codigo)[] erros) = await LerRecusaAsync(resposta);
        status.Should().Be(409);
        erros.Should().Equal(("numero", Codigo("numero_ja_em_uso_no_ano")), ("nome", Codigo("nome_ja_em_uso_no_periodo")));
    }

    [Fact(DisplayName = "Cada turma devolve o seu currículo; a oferta sem identificador do curso aceita turmas")]
    public async Task Cadastrar_CurriculoPorTurma()
    {
        Guid ofertaId = await _apoio.CriarOfertaAsync(null);
        await _apoio.CadastrarComSucessoAsync(ofertaId, Corpo(numero: 1, nome: "A", curriculo: "111"));
        await _apoio.CadastrarComSucessoAsync(ofertaId, Corpo(numero: 2, nome: "B", curriculo: "222"));

        JsonElement[] turmas = await _apoio.TurmasDaListaAsync(ofertaId);

        turmas.Select(static t => t.GetProperty("identificadorDoCurriculoNoSistemaAcademico").GetString()).Should().Equal("111", "222");
    }

    [Fact(DisplayName = "Oferta inexistente com turma válida é 404 só de oferta; com campo inválido, o campo vem antes")]
    public async Task Cadastrar_OfertaInexistente_404()
    {
        using HttpResponseMessage valida = await _apoio.CadastrarAsync(Guid.NewGuid(), Corpo());
        using HttpResponseMessage invalida = await _apoio.CadastrarAsync(Guid.NewGuid(), Corpo(periodo: 5));

        (int status, string? codigo, (string? Campo, string Codigo)[] erros) = await LerRecusaAsync(valida);
        status.Should().Be(404);
        codigo.Should().Be("uniplus.configuracao.oferta_curso.nao_encontrada");
        (_, _, (string? Campo, string Codigo)[] comCampo) = await LerRecusaAsync(invalida);
        comCampo.Select(static e => e.Campo).Should().Equal("periodoDeIngresso", null);
        erros.Should().NotContain(static e => e.Campo != null);
    }
}
