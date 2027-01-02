namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;

using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

/// <summary>A pessoa que tenta atribuir cadastros pela API, e a designada que os recebe.</summary>
internal sealed class AtribuicaoPelaRotaDeTeste(AssuncaoPelaRotaDeTeste pessoa, DesignacaoNaBanca destino) : IAsyncDisposable
{
    internal const string Justificativa = "Redistribuição por afastamento de quem avaliava.";

    internal AssuncaoPelaRotaDeTeste Pessoa => pessoa;
    internal CenarioDeCadastrosDaBanca Cenario => pessoa.Cenario;
    internal DesignacaoNaBanca Destino => destino;

    internal static async Task<AtribuicaoPelaRotaDeTeste> CriarAsync(
        CascadingFixture fixture, int? limite = null, string? forma = "ESCOLHA_DO_AVALIADOR")
    {
        return await SobreAsync(await AssuncaoPelaRotaDeTeste.CriarAsync(fixture, limite, forma));
    }

    /// <summary>Quem tenta atribuir os cadastros da banca de pré-análise.</summary>
    internal static async Task<AtribuicaoPelaRotaDeTeste> CriarNaPreAnaliseAsync(CascadingFixture fixture) =>
        await SobreAsync(await AssuncaoPelaRotaDeTeste.CriarNaPreAnaliseAsync(fixture));

    /// <summary>A pessoa informada tenta atribuir, e uma integrante nova da mesma banca recebe.</summary>
    internal static async Task<AtribuicaoPelaRotaDeTeste> SobreAsync(AssuncaoPelaRotaDeTeste pessoa) =>
        new(pessoa, await pessoa.Cenario.DesignarAsync(new PessoaDaBanca("emissor-do-destino", $"destino.ficticio.{Guid.NewGuid():N}")));

    /// <summary>A pessoa na função informada da banca da etapa e com a permissão de conduzir na unidade da fase.</summary>
    internal async Task HabilitarAsync(FuncaoNaBanca funcao = FuncaoNaBanca.Presidencia)
    {
        await pessoa.ConcederAsync(PermissaoSelecao.AvaliacoesConduzir.Codigo);
        await pessoa.DesignarAsync(funcao);
    }

    internal string Rota => RotaDe(Cenario.ProcessoId, Cenario.Banca.FaseId, Cenario.Banca.EtapaId!.Value, Cenario.Banca.BancaId);

    internal static string RotaDe(Guid processo, Guid fase, Guid etapa, Guid banca) =>
        $"/api/selecao/processos-seletivos/{processo}/fases/{fase}/etapas/{etapa}/bancas/{banca}/atribuicoes";

    internal object Corpo(params Guid[] cadastros) => new { avaliacaoIds = cadastros, designacaoId = destino.Id, justificativa = Justificativa };

    internal Task<HttpResponseMessage> AtribuirAsync(params Guid[] cadastros) => pessoa.EnviarAsync(Rota, Corpo(cadastros));

    public ValueTask DisposeAsync() => pessoa.DisposeAsync();
}
