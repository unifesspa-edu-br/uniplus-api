namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos.CenarioDaVotacaoPelaApi;

[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class AtribuicaoDoRecursoNaPropriaBancaEndpointTests(CascadingFixture fixture)
{
    [Theory]
    [InlineData("QUEM_AVALIOU")]
    [InlineData(null)]
    public async Task ReservaAQuemAvaliou_OutraPessoaNaoAssume(string? criterio)
    {
        await using CenarioDaVotacaoPelaApi cenario = await NaBancaDaAnaliseAsync(fixture, criterio, false);
        await cenario.AvaliadaPorAsync(cenario.Vice);
        (await PessoasAsync(cenario)).Should().Equal(cenario.Vice.Id);
        await RecusaSemDadosAsync(cenario, cenario.AssumirAsync(cenario.Integrante), HttpStatusCode.Conflict, JulgamentoDeRecursoErrorCodes.JaAtribuido);
        await LerAsync(cenario.AssumirAsync(cenario.Vice), HttpStatusCode.Created);
        (await cenario.JulgamentoGravadoAsync()).AtribuicaoVigente!.DesignacaoId.Should().Be(cenario.Vice.Id);
    }

    [Fact]
    public async Task SemPreferencia_NaoReservaAQuemAvaliou()
    {
        await using CenarioDaVotacaoPelaApi cenario = await NaBancaDaAnaliseAsync(fixture, "SEM_PREFERENCIA", false);
        await cenario.AvaliadaPorAsync(cenario.Vice);
        (await PessoasAsync(cenario)).Should().Contain(cenario.Integrante.Id);
        await LerAsync(cenario.AssumirAsync(cenario.Integrante), HttpStatusCode.Created);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(null)]
    public async Task Reserva_RedesignacaoPermitida_PresidenciaPassaComJustificativa(bool? redesignar)
    {
        await using CenarioDaVotacaoPelaApi cenario = await NaBancaDaAnaliseAsync(fixture, "QUEM_AVALIOU", redesignar);
        await cenario.AvaliadaPorAsync(cenario.Vice);
        (await PessoasAsync(cenario)).Should().Contain(cenario.Integrante.Id);
        await LerAsync(cenario.AtribuirAsync(cenario.Presidencia, cenario.Integrante.Id), HttpStatusCode.Created);
        AtribuicaoDoJulgamento atribuicao = (await cenario.JulgamentoGravadoAsync()).AtribuicaoVigente!;
        atribuicao.DesignacaoId.Should().Be(cenario.Integrante.Id);
        (await cenario.DecifrarAsync(atribuicao.Justificativa!)).Should().Be(Justificativa);
    }

    [Fact]
    public async Task Reserva_RedesignacaoProibida_ContinuaReservado()
    {
        await using CenarioDaVotacaoPelaApi cenario = await NaBancaDaAnaliseAsync(fixture, "QUEM_AVALIOU", false);
        await cenario.AvaliadaPorAsync(cenario.Vice);
        await RecusaSemDadosAsync(cenario, cenario.AtribuirAsync(cenario.Presidencia, cenario.Integrante.Id),
            HttpStatusCode.UnprocessableEntity, JulgamentoDeRecursoErrorCodes.RedesignacaoNaoPermitida);
        (await cenario.JulgamentoGravadoAsync()).AtribuicaoVigente.Should().BeNull();
        await LerAsync(cenario.AssumirAsync(cenario.Vice), HttpStatusCode.Created);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    [InlineData(null)]
    public async Task Atribuido_RedesignacaoRespeitaEdital(bool? redesignar)
    {
        await using CenarioDaVotacaoPelaApi cenario = await NaBancaDaAnaliseAsync(fixture, "SEM_PREFERENCIA", redesignar);
        Guid primeira = (await LerAsync(cenario.AssumirAsync(cenario.Vice), HttpStatusCode.Created)).GetProperty("atribuicaoId").GetGuid();
        Task<HttpResponseMessage> pedido = cenario.AtribuirAsync(cenario.Presidencia, cenario.Integrante.Id, primeira);
        if (redesignar == false)
        {
            await RecusaSemDadosAsync(cenario, pedido, HttpStatusCode.UnprocessableEntity, JulgamentoDeRecursoErrorCodes.RedesignacaoNaoPermitida);
        }
        else { await LerAsync(pedido, HttpStatusCode.Created); }
        (await cenario.JulgamentoGravadoAsync()).AtribuicaoVigente!.DesignacaoId
            .Should().Be(redesignar == false ? cenario.Vice.Id : cenario.Integrante.Id);
    }

    [Fact]
    public async Task Livre_SemRedesignacao_PresidenciaDesigna()
    {
        await using CenarioDaVotacaoPelaApi cenario = await NaBancaDaAnaliseAsync(fixture, "SEM_PREFERENCIA", false);
        await LerAsync(cenario.AtribuirAsync(cenario.Presidencia, cenario.Integrante.Id), HttpStatusCode.Created);
        (await cenario.JulgamentoGravadoAsync()).AtribuicaoVigente!.DesignacaoId.Should().Be(cenario.Integrante.Id);
    }

    [Fact]
    public async Task QuemAvaliouSubstituido_SubstitutoAssume()
    {
        await using CenarioDaVotacaoPelaApi cenario = await NaBancaDaAnaliseAsync(fixture, "QUEM_AVALIOU", false);
        await cenario.AvaliadaPorAsync(cenario.Integrante);
        DesignacaoNaBanca suplente = await cenario.DesignarAsync(FuncaoNaBanca.Integrante, TitularidadeNaBanca.Suplente);
        await cenario.SubstituirAsync(cenario.Integrante, suplente);
        (await PessoasAsync(cenario)).Should().Contain(suplente.Id);
        await LerAsync(cenario.AssumirAsync(suplente), HttpStatusCode.Created);
    }

    [Fact]
    public async Task SubstituicaoTerminada_SuplenteNaoAssumeETitularAssume()
    {
        await using CenarioDaVotacaoPelaApi cenario = await NaBancaDaAnaliseAsync(fixture, "QUEM_AVALIOU", false);
        await cenario.AvaliadaPorAsync(cenario.Integrante);
        DesignacaoNaBanca suplente = await cenario.DesignarAsync(FuncaoNaBanca.Integrante, TitularidadeNaBanca.Suplente);
        SubstituicaoNaBanca substituicao = await cenario.Processo.SubstituirAsync(cenario.Integrante, suplente,
            PeriodoDaSubstituicao.Criar(DateTimeOffset.UtcNow.AddMinutes(-2), DateTimeOffset.UtcNow.AddMinutes(-1)));
        substituicao.EncerradaEm.Should().BeBefore(DateTimeOffset.UtcNow);
        (await cenario.JulgamentoGravadoAsync()).AtribuicaoVigente.Should().BeNull();
        (await PessoasAsync(cenario)).Should().Equal(cenario.Integrante.Id);
        using HttpResponseMessage recusa = await cenario.AssumirAsync(suplente);
        recusa.StatusCode.Should().Be(HttpStatusCode.NotFound);
        await LerAsync(cenario.AssumirAsync(cenario.Integrante), HttpStatusCode.Created);
        ((await cenario.JulgamentoGravadoAsync()).AtribuicaoVigente?.DesignacaoId).Should().Be(cenario.Integrante.Id);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task QuemAvaliouSaiuSemSubstituto_EsperaPresidencia(bool redesignar)
    {
        await using CenarioDaVotacaoPelaApi cenario = await NaBancaDaAnaliseAsync(fixture, "QUEM_AVALIOU", redesignar);
        await cenario.AvaliadaPorAsync(cenario.Integrante);
        await cenario.RevogarAsync(cenario.Integrante);
        await RecusaSemDadosAsync(cenario, cenario.AssumirAsync(cenario.Vice), HttpStatusCode.UnprocessableEntity, JulgamentoDeRecursoErrorCodes.NaoPermiteAssumir);
        await RecusaSemDadosAsync(cenario, cenario.AssumirAsync(cenario.Presidencia), HttpStatusCode.UnprocessableEntity, JulgamentoDeRecursoErrorCodes.NaoPermiteAssumir);
        Task<HttpResponseMessage> pedido = cenario.AtribuirAsync(cenario.Presidencia, cenario.Vice.Id);
        if (redesignar) { await LerAsync(pedido, HttpStatusCode.Created); }
        else { await RecusaSemDadosAsync(cenario, pedido, HttpStatusCode.UnprocessableEntity, JulgamentoDeRecursoErrorCodes.RedesignacaoNaoPermitida); }
        ((await cenario.JulgamentoGravadoAsync()).AtribuicaoVigente?.DesignacaoId).Should().Be(redesignar ? cenario.Vice.Id : null);
    }

    [Fact]
    public async Task SomenteOutroAvaliador_QuemAvaliouNaoAssumeNemRecebe()
    {
        await using CenarioDaVotacaoPelaApi cenario = await NaBancaDaAnaliseAsync(fixture, "SOMENTE_OUTRO_AVALIADOR", false);
        await cenario.AvaliadaPorAsync(cenario.Vice);
        (await PessoasAsync(cenario)).Should().NotContain(cenario.Vice.Id).And.Contain(cenario.Integrante.Id);
        await RecusaSemDadosAsync(cenario, cenario.AssumirAsync(cenario.Vice), HttpStatusCode.UnprocessableEntity, JulgamentoDeRecursoErrorCodes.ExigeOutroAvaliador);
        await RecusaSemDadosAsync(cenario, cenario.AtribuirAsync(cenario.Presidencia, cenario.Vice.Id), HttpStatusCode.UnprocessableEntity, JulgamentoDeRecursoErrorCodes.ExigeOutroAvaliador);
        await LerAsync(cenario.AtribuirAsync(cenario.Presidencia, cenario.Integrante.Id), HttpStatusCode.Created);
    }

    [Fact]
    public async Task PessoaComRecursoSaiu_ConsultaEsperaNovaAtribuicaoSemTrocarPessoa()
    {
        await using CenarioDaVotacaoPelaApi cenario = await NaBancaDaAnaliseAsync(fixture, "SEM_PREFERENCIA", false);
        await LerAsync(cenario.AssumirAsync(cenario.Integrante), HttpStatusCode.Created);
        await cenario.RevogarAsync(cenario.Integrante);
        JsonElement consulta = await LerAsync(cenario.ConsultarAsync(cenario.Presidencia), HttpStatusCode.OK);
        consulta.GetProperty("atribuicao").GetProperty("situacao").GetProperty("codigo").GetString().Should().Be("AGUARDA_NOVA_ATRIBUICAO");
        (await cenario.JulgamentoGravadoAsync()).AtribuicaoVigente!.DesignacaoId.Should().Be(cenario.Integrante.Id);
    }

    private static async Task<Guid[]> PessoasAsync(CenarioDaVotacaoPelaApi cenario) =>
        [.. (await LerAsync(cenario.ListarPessoasQuePodemReceberAsync(cenario.Presidencia), HttpStatusCode.OK))
            .EnumerateArray().Select(static pessoa => pessoa.GetProperty("designacaoId").GetGuid())];

    private static async Task RecusaSemDadosAsync(CenarioDaVotacaoPelaApi cenario, Task<HttpResponseMessage> pedido, HttpStatusCode status, string codigo)
    {
        JsonElement recusa = await LerAsync(pedido, status);
        string numero = await cenario.Processo.Contexto.Set<ComprovanteInscricao>().Where(item => item.InscricaoId == cenario.Julgamento.InscricaoId)
            .Select(static item => item.NumeroInscricao).SingleAsync();
        recusa.GetProperty("code").GetString().Should().Be(codigo);
        recusa.GetRawText().Should().NotContain(PersonasDeTeste.NomeFernandaDrumond).And.NotContain(PersonasDeTeste.NomeSocialFernandaDrumond)
            .And.NotContain(numero).And.NotContain(cenario.Julgamento.InscricaoId.ToString());
    }
}
