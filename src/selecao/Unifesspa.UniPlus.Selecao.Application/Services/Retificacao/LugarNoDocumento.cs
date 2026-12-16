namespace Unifesspa.UniPlus.Selecao.Application.Services.Retificacao;

using System.Globalization;

using DocumentoDaConfiguracao;

using Domain.ProcessosSeletivos.Retificacao;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;

/// <summary>
/// Onde a comparação está no documento enviado: o ponteiro do ponto, a lista de partes com chave e a chave da parte que o
/// contêm (nulos fora delas) e o caminho do valor dentro da parte, ou desde a raiz quando nenhuma parte o contém.
/// </summary>
internal sealed record LugarNoDocumento(string Ponteiro, string? Bloco, string? Chave, IReadOnlyList<string> Caminho)
{
    public static LugarNoDocumento Raiz { get; } = new(string.Empty, null, null, []);

    public LugarNoDocumento Em(string propriedade) =>
        this with { Ponteiro = PonteiroJson.Acrescentar(Ponteiro, propriedade), Caminho = [.. Caminho, propriedade] };

    public LugarNoDocumento NaPosicao(int posicao)
    {
        string indice = posicao.ToString(CultureInfo.InvariantCulture);

        return this with { Ponteiro = PonteiroJson.Acrescentar(Ponteiro, indice), Caminho = [.. Caminho, indice] };
    }

    /// <summary>
    /// A parte com chave na posição dada desta lista: a primeira parte que o documento atravessa abre o caminho dela, e as que
    /// vêm dentro dela entram no caminho pela chave.
    /// </summary>
    public LugarNoDocumento NaParte(int posicao, string chave)
    {
        string ponteiro = PonteiroJson.Acrescentar(Ponteiro, posicao.ToString(CultureInfo.InvariantCulture));

        return Chave is null
            ? new(ponteiro, Ponteiro, chave, [])
            : this with { Ponteiro = ponteiro, Caminho = [.. Caminho, chave] };
    }

    /// <summary>O valor deste ponto mudou: o campo é o caminho dele dentro da parte.</summary>
    public AlteracoesDoDocumento.Alteracao ValorAlterado() =>
        new(Bloco ?? BlocoDoTopo(), Chave, Caminho.Count == 0 ? null : string.Join('/', Caminho), Ponteiro, TipoDaAlteracao.CampoAlterado);

    /// <summary>A parte foi incluída, retirada ou reordenada nesta lista; o ponteiro aponta <paramref name="ponteiro"/>.</summary>
    public AlteracoesDoDocumento.Alteracao ParteAlterada(string ponteiro, string? chaveDaParte, TipoDaAlteracao tipo) =>
        new(Bloco ?? Ponteiro, Chave ?? chaveDaParte,
            Chave is null || Caminho.Count == 0 ? null : string.Join('/', Caminho), ponteiro, tipo);

    public string PonteiroDaParteAlterada(int posicao, TipoDaAlteracao tipo)
    {
        AlteracoesDoDocumento.Alteracao alteracao = ParteAlterada(Ponteiro, null, tipo);
        return Chave is null || BancaRetirada.Corresponde(alteracao) || MudancaDaBancaMantida.De(alteracao) is not null
            ? Ponteiro : NaPosicao(posicao).Ponteiro;
    }

    // O bloco de quem não está numa lista com chave é o primeiro nível do documento que o contém.
    private string BlocoDoTopo() =>
        PonteiroNoDocumento.SegmentosDoPonteiro(Ponteiro) is [var primeiro, ..] ? PonteiroJson.Acrescentar(string.Empty, primeiro) : string.Empty;
}
