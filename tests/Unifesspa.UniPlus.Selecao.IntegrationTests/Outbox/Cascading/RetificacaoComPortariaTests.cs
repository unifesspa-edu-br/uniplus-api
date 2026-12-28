namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.CenarioDeProcessoComDuasBancas;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.RetificacaoDeProcessoPublicadoDeTeste;

/// <summary>A portaria acompanha a retificação que retira bancas: o vínculo com a análise e o das pessoas dela.</summary>
[Collection(CascadingCollection.Name)]
public sealed class RetificacaoComPortariaTests(CascadingFixture fixture)
{
    private const string Homologacao = "BANCA_HOMOLOGACAO_INSCRICOES";

    private readonly CenarioDeProcessoComDuasBancas _cenario = new(fixture);

    [Fact(DisplayName = "Retirada a primeira banca da análise, a portaria e a pessoa passam à banca que a identifica")]
    public async Task Retificar_RetiradaDaPrimeiraBancaDaAnalise_PortariaEPessoaPassamASeguinte()
    {
        (HttpClient cliente, Guid processo, _, Guid primeira, Guid segunda, JsonObject vigente, _) =
            await _cenario.PublicarComDuasBancasAsync(nameof(Retificar_RetiradaDaPrimeiraBancaDaAnalise_PortariaEPessoaPassamASeguinte));
        Guid portaria = await CadastrarComPessoaAsync(processo, "1", primeira);
        Guid documento = await PublicacaoPeloEndpointDeTeste.SemearDocumentoConfirmadoAsync(fixture.Factory, processo);

        await RetificarAsync(cliente, processo, documento, Sem(vigente, BancaMantida), "001/2026-R2");

        PortariaDeDesignacao gravada = await LerAsync(portaria);
        gravada.Analises.Select(a => a.AnaliseId).Should().Equal(segunda);
        gravada.Pessoas.Should().ContainSingle().Which.AnaliseId.Should().Be(segunda);
    }

    [Fact(DisplayName = "A retificação que deixaria pessoas da portaria sem análise é recusada e nada muda")]
    public async Task Retificar_AnaliseComPessoasNaPortaria_RecusaSemGravar()
    {
        (HttpClient cliente, Guid processo, _, _, Guid banca, JsonObject vigente, _) = await _cenario.PublicarComDuasBancasAsync(
            nameof(Retificar_AnaliseComPessoasNaPortaria_RecusaSemGravar), tipoBancaRetirada: Homologacao);
        Guid portaria = await CadastrarComPessoaAsync(processo, "1", banca);
        Guid documento = await PublicacaoPeloEndpointDeTeste.SemearDocumentoConfirmadoAsync(fixture.Factory, processo);

        using HttpResponseMessage resposta = await EnviarComAConfiguracaoAsync(
            cliente, processo, documento, SemBancaRetirada(vigente), null);

        await ApoioDaComposicaoConcorrente.ConferirRecusaAsync(
            resposta, "uniplus.selecao.retificacao.banca_com_pessoas_na_portaria_nao_sai");
        PortariaDeDesignacao gravada = await LerAsync(portaria);
        gravada.Analises.Select(a => a.AnaliseId).Should().Equal(banca);
        gravada.Pessoas.Should().ContainSingle().Which.AnaliseId.Should().Be(banca);
        (await VersoesEmOrdemAsync(fixture, processo)).Should().HaveCount(2);
    }

    [Fact(DisplayName = "A troca da única banca da análise com pessoa na portaria é recusada e nada muda")]
    public async Task Retificar_TrocaDaUnicaBancaComPessoaNaPortaria_RecusaSemGravar()
    {
        (HttpClient cliente, Guid processo, _, _, Guid banca, JsonObject vigente, _) = await _cenario.PublicarComDuasBancasAsync(
            nameof(Retificar_TrocaDaUnicaBancaComPessoaNaPortaria_RecusaSemGravar), tipoBancaRetirada: Homologacao);
        Guid portaria = await CadastrarComPessoaAsync(processo, "1", banca);
        Guid documento = await PublicacaoPeloEndpointDeTeste.SemearDocumentoConfirmadoAsync(fixture.Factory, processo);
        JsonObject alterada = SemBancaRetirada(vigente);
        BancasDaFase(alterada).Add(NovaBanca("banca_substituta", Homologacao));
        using HttpResponseMessage resposta = await EnviarComAConfiguracaoAsync(cliente, processo, documento, alterada, null);
        await ApoioDaComposicaoConcorrente.ConferirRecusaAsync(resposta, "uniplus.selecao.retificacao.banca_com_pessoas_na_portaria_nao_sai");
        JsonNode.Parse(await resposta.Content.ReadAsStringAsync())!["errors"]!.AsArray().Should().ContainSingle();
        PortariaDeDesignacao gravada = await LerAsync(portaria);
        gravada.Analises.Select(a => a.AnaliseId).Should().Equal(banca);
        gravada.Pessoas.Should().ContainSingle().Which.AnaliseId.Should().Be(banca);
        (await VersoesEmOrdemAsync(fixture, processo)).Should().HaveCount(2);
    }

    [Fact(DisplayName = "Portaria sem pessoa ativa não segura a retificação que retira a única análise dela, e fica sem análise")]
    public async Task Retificar_AnaliseDePortariaSemPessoaAtiva_PortariaFicaSemAnalise()
    {
        (HttpClient cliente, Guid processo, _, _, Guid banca, JsonObject vigente, _) = await _cenario.PublicarComDuasBancasAsync(
            nameof(Retificar_AnaliseDePortariaSemPessoaAtiva_PortariaFicaSemAnalise), tipoBancaRetirada: Homologacao);
        Guid vazia = await CadastrarAsync(processo, "1", banca);
        Guid comRetirada = await CadastrarComPessoaRetiradaAsync(processo, "2", banca);
        Guid documento = await PublicacaoPeloEndpointDeTeste.SemearDocumentoConfirmadoAsync(fixture.Factory, processo);

        await RetificarAsync(cliente, processo, documento, SemBancaRetirada(vigente), "001/2026-R2");

        (await LerAsync(vazia)).Analises.Should().BeEmpty();
        PortariaDeDesignacao gravada = await LerAsync(comRetirada);
        gravada.Analises.Should().BeEmpty();
        gravada.Pessoas.Should().ContainSingle().Which.Retirada.Should().BeTrue();
    }

    private static JsonObject Sem(JsonObject vigente, string chave)
    {
        JsonObject alterada = vigente.DeepClone().AsObject();
        JsonArray bancas = BancasDaFase(alterada);
        bancas.Remove(bancas.Single(banca => banca!["chave"]!.GetValue<string>() == chave));
        return alterada;
    }

    private Task<Guid> CadastrarAsync(Guid processo, string numero, Guid analise) =>
        EstadoDaRetificacaoNoBanco.ConsultarAsync(fixture.Factory.Services, async contexto =>
            (await PortariasNoBancoDeTeste.CadastrarAsync(contexto, processo, numero, analise)).Id);

    private async Task<Guid> CadastrarComPessoaAsync(Guid processo, string numero, Guid analise)
    {
        Guid portaria = await CadastrarAsync(processo, numero, analise);
        await EstadoDaRetificacaoNoBanco.ConsultarAsync(fixture.Factory.Services, contexto =>
            PortariasNoBancoDeTeste.IncluirAsync(contexto, portaria, new("emissor", Guid.NewGuid().ToString())));
        return portaria;
    }

    private async Task<Guid> CadastrarComPessoaRetiradaAsync(Guid processo, string numero, Guid analise)
    {
        Guid portaria = await CadastrarAsync(processo, numero, analise);
        await EstadoDaRetificacaoNoBanco.ConsultarAsync(fixture.Factory.Services, async contexto =>
        {
            PessoaDaBanca conta = new("emissor", Guid.NewGuid().ToString());
            Guid pessoa = (await PortariasNoBancoDeTeste.IncluirAsync(contexto, portaria, conta)).Id;
            PortariaDeDesignacao gravada = await contexto.Set<PortariaDeDesignacao>().Include(p => p.Pessoas)
                .SingleAsync(p => p.Id == portaria);
            gravada.Retirar(pessoa, new("emissor", "unidade"), DateTimeOffset.UtcNow).IsSuccess.Should().BeTrue();
            await contexto.SaveChangesAsync();
        });
        return portaria;
    }

    private Task<PortariaDeDesignacao> LerAsync(Guid portaria) =>
        EstadoDaRetificacaoNoBanco.ConsultarAsync(fixture.Factory.Services, contexto =>
            contexto.Set<PortariaDeDesignacao>().AsNoTracking().Include(p => p.Analises).Include(p => p.Pessoas)
                .SingleAsync(p => p.Id == portaria));
}
