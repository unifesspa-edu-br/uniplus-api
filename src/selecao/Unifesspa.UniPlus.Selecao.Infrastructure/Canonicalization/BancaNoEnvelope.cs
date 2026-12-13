namespace Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

using System.Text.Json.Nodes;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// O que a banca da fase e a da etapa guardam em comum no envelope: a identidade, a posição no tipo, a cópia do tipo e a regra.
/// </summary>
internal sealed record BancaLida(ChaveLocal Chave, Guid Id, int PosicaoNoTipo, TipoDeBancaCopiado Tipo, RegraDeDeliberacao? Regra, ConsequenciaDoDescumprimento? ConsequenciaDaAusencia, DeclaracoesOpcionaisDaBancaLidas DeclaracoesOpcionais)
{
    /// <summary>
    /// Lê a banca. A posição no tipo é lida como está no envelope e conferida contra a que a fase ou a etapa atribui, depois
    /// que as bancas chegam a ela (<see cref="BancasLidas{TBanca}.ExigirQueSeguemARaiz"/>): quem numera é a raiz, na ordem de
    /// chegada, e a leitura sozinha só enxerga que a posição começa em 1.
    /// </summary>
    internal static BancaLida? Ler(LeitorEnvelope leitor, JsonObject item, string path)
    {
        ChaveLocal chave = ChavesNoEnvelope.Ler(leitor, item, path);
        Guid id = leitor.Identificador(item, "id", path);
        int posicaoNoTipo = LerPosicaoNoTipo(leitor, item, path);
        TipoDeBancaCopiado? tipo = leitor.Falhou ? null : TipoDeBancaNoEnvelope.Ler(leitor, item, path);
        RegraDeDeliberacao? regra = RegraDeDeliberacaoNoEnvelope.Ler(leitor, item, path);

        ConsequenciaDoDescumprimento? consequencia = leitor.CodigoDeContratoOpcional<ConsequenciaDoDescumprimento>(item, "consequenciaDaAusencia", path);
        DeclaracoesOpcionaisDaBancaLidas opcionais = LerDeclaracoesOpcionais(leitor, item, path);
        return leitor.Falhou ? null : new BancaLida(chave, id, posicaoNoTipo, tipo!, regra, consequencia, opcionais);
    }

    private static DeclaracoesOpcionaisDaBancaLidas LerDeclaracoesOpcionais(LeitorEnvelope leitor, JsonObject item, string path) =>
        ChavesDaBancaNoEnvelope.GuardaAsDeclaracoesOpcionais(leitor.SchemaVersion) && !leitor.Falhou
            ? new(LerDistribuicao(leitor, item, path), SessaoELiberacaoDaBancaNoEnvelope.Ler(leitor, item, path))
            : DeclaracoesOpcionaisDaBancaLidas.Ausentes;

    private static DistribuicaoLida LerDistribuicao(LeitorEnvelope leitor, JsonObject item, string path)
    {
        if (leitor.Falhou || !ChavesDaBancaNoEnvelope.GuardaAsDeclaracoesOpcionais(leitor.SchemaVersion))
        {
            return DistribuicaoLida.Ausente;
        }

        int? limite = leitor.InteiroOpcional(item, "limiteDeCadastrosPorAvaliador", path);
        FormaDeAtribuicaoAosAvaliadores? forma = leitor.CodigoDeContratoOpcional<FormaDeAtribuicaoAosAvaliadores>(item, "formaDeAtribuicaoAosAvaliadores", path);

        return limite is < 1
            ? leitor.Malformado<DistribuicaoLida>($"{path}.limiteDeCadastrosPorAvaliador", "o limite de cadastros começa em 1.")
            : new DistribuicaoLida(limite, forma);
    }

    private static int LerPosicaoNoTipo(LeitorEnvelope leitor, JsonObject item, string path)
    {
        int posicao = leitor.Inteiro(item, "posicaoNoTipo", path);

        return !leitor.Falhou && posicao < 1
            ? leitor.Malformado<int>($"{path}.posicaoNoTipo", "a posição no tipo começa em 1.")
            : posicao;
    }
}

/// <summary>O limite de cadastros por avaliador e a forma de atribuição da banca como o envelope os guarda; ambos nulos quando a banca não os declara.</summary>
internal readonly record struct DistribuicaoLida(int? Limite, FormaDeAtribuicaoAosAvaliadores? Forma)
{
    internal static DistribuicaoLida Ausente => new(null, null);
}

/// <summary>As declarações opcionais da banca como o envelope as guarda: a distribuição dos cadastros, a sessão e a liberação da declaração de participação.</summary>
internal readonly record struct DeclaracoesOpcionaisDaBancaLidas(DistribuicaoLida Distribuicao, SessaoELiberacaoDaBanca SessaoELiberacao)
{
    internal static DeclaracoesOpcionaisDaBancaLidas Ausentes => new(DistribuicaoLida.Ausente, new(null, null));
}
