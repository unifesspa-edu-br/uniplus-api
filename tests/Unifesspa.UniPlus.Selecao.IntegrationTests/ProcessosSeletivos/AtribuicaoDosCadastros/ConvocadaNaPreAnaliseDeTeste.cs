namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;

using Microsoft.AspNetCore.Mvc.Testing;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Cenarios;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.DocumentosDaConvocacaoPelaBordaDeTeste;

/// <summary>
/// A candidata inscrita e convocada num processo com banca de pré-análise, com o documento anexado e o formulário pronto para envio, e a pessoa
/// designada que assume o cadastro dela. Pessoas fictícias.
/// </summary>
internal sealed record ConvocadaNaPreAnaliseDeTeste(
    CandidataInscritaDeTeste Candidata,
    AssuncaoPelaRotaDeTeste Avaliadora,
    DesignacaoNaBanca Designacao,
    ConvocadoDaPreAnaliseDeTeste Convocado) : IAsyncDisposable
{
    internal Guid ConvocacaoId => Convocado.Convocacao.Id;

    /// <param name="permiteEnviarEmAnalise">O que o formulário da habilitação declara; nulo quando nada declara.</param>
    /// <param name="bancaDeAnalise">A banca que decide, numa etapa da fase da chamada; nula quando o teste não precisa dela.</param>
    /// <param name="ajustar">O que o teste muda no processo, já com as bancas, antes de ele ser publicado.</param>
    internal static async Task<ConvocadaNaPreAnaliseDeTeste> CriarAsync(
        CascadingFixture fixture, string nomeDoProcesso, bool? permiteEnviarEmAnalise = null, BancaDaEtapa? bancaDeAnalise = null,
        Action<ProcessoSeletivo>? ajustar = null)
    {
        ProcessoSeletivo processo = Montar(
            ProcessoComHabilitacaoDeTeste.Montar(nomeDoProcesso, agrupaEtapas: bancaDeAnalise is not null), permiteEnviarEmAnalise, bancaDeAnalise);
        ajustar?.Invoke(processo);
        CandidataInscritaDeTeste candidata = await CandidataInscritaDeTeste.CriarAsync(fixture, processo);
        AssuncaoPelaRotaDeTeste avaliadora = await AssuncaoPelaRotaDeTeste.SobrePublicadoAsync(fixture, candidata.Processo.Id);
        DesignacaoNaBanca designacao = await avaliadora.HabilitarPessoaAsync();
        Guid convocacao = (await candidata.ConvocarAsync("AC", candidata.InscricaoId))[0];
        await AnexarVerificadoAsync(candidata, convocacao, ProcessoComHabilitacaoDeTeste.DocumentoDeTodos);
        ConvocadoDaPreAnaliseDeTeste convocado = await ConvocadoDaPreAnaliseDeTeste.EncaminharAsync(
            avaliadora.Cenario, new(convocacao, candidata.InscricaoId, "AC"));
        return new(candidata, avaliadora, designacao, convocado);
    }

    /// <summary>Pede a assunção no host informado ou, sem ele, no da candidata, que tem o relógio no prazo de envio.</summary>
    internal Task<HttpResponseMessage> AssumirAsync(WebApplicationFactory<HostAssemblyMarker>? host = null) =>
        Avaliadora.AssumirAsync(Avaliadora.Rota(Convocado.Cadastro), host: host ?? Candidata.Host);

    public async ValueTask DisposeAsync()
    {
        await Avaliadora.DisposeAsync();
        await Candidata.DisposeAsync();
    }

    private static ProcessoSeletivo Montar(ProcessoSeletivo processo, bool? permiteEnviarEmAnalise, BancaDaEtapa? bancaDeAnalise)
    {
        processo.Formularios.Single(static formulario => formulario.Codigo.Valor == Habilitacao)
            .DeclararEnvioComOCadastroEmAnalise(permiteEnviarEmAnalise);
        PreAnaliseDeTeste.DeclararSobreAFase(processo, ProcessoComHabilitacaoDeTeste.FaseDaChamada);
        if (bancaDeAnalise is not null) PreAnaliseDeTeste.AcrescentarAnalise(processo, bancaDeAnalise, FormulariosDoProcessoDeTeste.Habilitacao);
        // O processo com habilitação tem cotas: cada banca precisa atender todas as modalidades para o edital publicar.
        PublicoDasEtapasDeTeste.DeclararBancas(processo, substituir: true);
        return processo;
    }
}
