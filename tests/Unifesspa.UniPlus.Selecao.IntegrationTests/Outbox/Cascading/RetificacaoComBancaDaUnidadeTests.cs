namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.CenarioDeProcessoComDuasBancas;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.RetificacaoDeProcessoPublicadoDeTeste;

/// <summary>Retirar do edital uma banca que tem outra cadastrada pela unidade ao lado: as duas saem juntas, ou nenhuma sai.</summary>
[Collection(CascadingCollection.Name)]
public sealed class RetificacaoComBancaDaUnidadeTests(CascadingFixture fixture)
{
    private readonly CenarioDeProcessoComDuasBancas _cenario = new(fixture);

    [Fact(DisplayName = "Sem designação nem ato, a cadastrada sai na mesma versão que a origem")]
    public async Task Retificar_SemImpedimento_RetiraAsDuas()
    {
        (HttpClient cliente, Guid processo, _, Guid mantida, Guid retirada, JsonObject vigente, _) =
            await _cenario.PublicarComDuasBancasAsync(nameof(Retificar_SemImpedimento_RetiraAsDuas));
        Guid cadastrada = await CadastrarAsync(retirada);
        Guid daMantida = await CadastrarAsync(mantida);

        await _cenario.RetirarBancaAsync(cliente, processo, vigente);

        (await RetiradasNaVersaoAsync(retirada, cadastrada)).Should().Equal(3, 3);
        (await RetiradasNaVersaoAsync(mantida, daMantida)).Should().OnlyContain(static versao => versao == null);
    }

    [Fact(DisplayName = "A designação só na cadastrada recusa a retirada da origem, e nenhuma das duas sai")]
    public async Task Retificar_CadastradaComDesignacao_RecusaSemGravar()
    {
        (HttpClient cliente, Guid processo, _, _, Guid retirada, JsonObject vigente, _) =
            await _cenario.PublicarComDuasBancasAsync(nameof(Retificar_CadastradaComDesignacao_RecusaSemGravar));
        Guid cadastrada = await CadastrarAsync(retirada);
        await _cenario.DesignarPessoaAsync(processo, cadastrada);
        Guid documento = await PublicacaoPeloEndpointDeTeste.SemearDocumentoConfirmadoAsync(fixture.Factory, processo);

        using HttpResponseMessage resposta = await EnviarComAConfiguracaoAsync(cliente, processo, documento, SemBancaRetirada(vigente), null);

        JsonElement recusa = (await resposta.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors").EnumerateArray().Should().ContainSingle().Subject;
        recusa.GetProperty("code").GetString().Should().Be(ApoioDaComposicaoConcorrente.CodigoNaRespostaDaBancaComDesignacao);
        recusa.GetProperty("message").GetString().Should().Contain("cadastrou ao lado da banca de nome-chave 'banca_retirada'");
        (await RetiradasNaVersaoAsync(retirada, cadastrada)).Should().OnlyContain(static versao => versao == null);
    }

    private async Task<Guid> CadastrarAsync(Guid origem)
    {
        Guid cadastrada = Guid.Empty;
        await EstadoDaRetificacaoNoBanco.ConsultarAsync(fixture.Factory.Services, async contexto =>
        {
            IdentidadeDaBanca banca = IdentidadeDaBanca.CadastrarAoLadoDe(
                await contexto.Set<IdentidadeDaBanca>().AsNoTracking().SingleAsync(identidade => identidade.Id == origem));
            contexto.AddRange(banca, CadastroDaBanca.Cadastrar(
                banca, new("Banca da tarde", "Bloco 1", []), ApoioDoCadastroDasBancas.Autora, ApoioDoCadastroDasBancas.Instante).Value!);
            await contexto.SaveChangesAsync();
            cadastrada = banca.Id;
        });
        return cadastrada;
    }

    private async Task<int?[]> RetiradasNaVersaoAsync(params Guid[] bancas)
    {
        Dictionary<Guid, int?> lidas = [];
        await EstadoDaRetificacaoNoBanco.ConsultarAsync(fixture.Factory.Services, async contexto =>
            lidas = await contexto.Set<IdentidadeDaBanca>().AsNoTracking().Where(banca => bancas.Contains(banca.Id))
                .ToDictionaryAsync(static banca => banca.Id, static banca => banca.RetiradaNaVersao));
        return [.. bancas.Select(banca => lidas[banca])];
    }
}
