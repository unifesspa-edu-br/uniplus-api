namespace Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

using System.Text.Json.Nodes;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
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
        VersoesDoEnvelope.GuardaAsDeclaracoesDaVersao0060(leitor.SchemaVersion) && !leitor.Falhou
            ? new(LerDistribuicao(leitor, item, path), SessaoELiberacaoDaBancaNoEnvelope.Ler(leitor, item, path), ConferenciaDaBancaNoEnvelope.Ler(leitor, item, path), ImpedimentoDeQuemAvaliouNoEnvelope.Ler(leitor, item, path))
            {
                PresidenciaPodeRedesignarAnalise = LerBooleanoNovo(leitor, item, path, "presidenciaPodeRedesignarAnalise"),
                PresidenciaPodeRedesignarRecurso = LerBooleanoNovo(leitor, item, path, "presidenciaPodeRedesignarRecurso"),
                BancaQueJulgaORecurso = VersoesDoEnvelope.GuardaAsDeclaracoesDaVersao0068(leitor.SchemaVersion) ? leitor.CodigoDeContratoOpcional<BancaQueJulgaORecurso>(item, "bancaQueJulgaORecurso", path) : null,
            }
            : DeclaracoesOpcionaisDaBancaLidas.Ausentes;

    private static bool? LerBooleanoNovo(LeitorEnvelope leitor, JsonObject item, string path, string chave) =>
        !VersoesDoEnvelope.GuardaAsDeclaracoesDaVersao0068(leitor.SchemaVersion) || leitor.Falhou || item[chave] is null ? null : leitor.Booleano(item, chave, path);

    private static DistribuicaoDosCadastrosDaBanca LerDistribuicao(LeitorEnvelope leitor, JsonObject item, string path)
    {
        int? limite = leitor.InteiroOpcional(item, "limiteDeCadastrosPorAvaliador", path);
        FormaDeAtribuicaoAosAvaliadores? forma = leitor.CodigoDeContratoOpcional<FormaDeAtribuicaoAosAvaliadores>(item, "formaDeAtribuicaoAosAvaliadores", path);
        if (leitor.Falhou) return DistribuicaoDosCadastrosDaBanca.NaoDeclarada;
        CriterioDeAtribuicaoDoRecurso? criterio = VersoesDoEnvelope.GuardaAsDeclaracoesDaVersao0068(leitor.SchemaVersion)
            ? leitor.CodigoDeContratoOpcional<CriterioDeAtribuicaoDoRecurso>(item, "criterioDeAtribuicaoDoRecurso", path) : null;
        if (leitor.Falhou) return DistribuicaoDosCadastrosDaBanca.NaoDeclarada;
        Result<DistribuicaoDosCadastrosDaBanca> resultado = DistribuicaoDosCadastrosDaBanca.Criar(limite, forma?.Codigo(), path, criterio?.Codigo());
        if (resultado.Value is { } distribuicao) return distribuicao;
        FieldError erro = resultado.Errors[0];
        return leitor.Malformado<DistribuicaoDosCadastrosDaBanca>($"{path}.{erro.Field}", erro.Error.Message);
    }

    private static int LerPosicaoNoTipo(LeitorEnvelope leitor, JsonObject item, string path)
    {
        int posicao = leitor.Inteiro(item, "posicaoNoTipo", path);

        return !leitor.Falhou && posicao < 1
            ? leitor.Malformado<int>($"{path}.posicaoNoTipo", "a posição no tipo começa em 1.")
            : posicao;
    }
}

/// <summary>As declarações opcionais da banca como o envelope as guarda: a distribuição dos cadastros, a sessão, a liberação da declaração de participação, as modalidades atendidas e os itens de conferência.</summary>
internal readonly record struct DeclaracoesOpcionaisDaBancaLidas(DistribuicaoDosCadastrosDaBanca Distribuicao, SessaoELiberacaoDaBanca SessaoELiberacao, ConferenciaDaBancaLida Conferencia, bool? ImpedeQuemAvaliouDeJulgarORecurso)
{
    internal bool? PresidenciaPodeRedesignarAnalise { get; init; }
    internal bool? PresidenciaPodeRedesignarRecurso { get; init; }
    internal BancaQueJulgaORecurso? BancaQueJulgaORecurso { get; init; }
    internal static DeclaracoesOpcionaisDaBancaLidas Ausentes => new(DistribuicaoDosCadastrosDaBanca.NaoDeclarada, new(null, null), ConferenciaDaBancaLida.Ausente, null);

    internal DeclaracoesOpcionaisDaBanca ParaBanca() => new(
        Distribuicao, SessaoELiberacao, Conferencia.Modalidades.Declaradas, Conferencia.Itens, ImpedeQuemAvaliouDeJulgarORecurso)
    {
        PresidenciaPodeRedesignarAnalise = PresidenciaPodeRedesignarAnalise,
        PresidenciaPodeRedesignarRecurso = PresidenciaPodeRedesignarRecurso,
        BancaQueJulgaORecurso = BancaQueJulgaORecurso,
    };
}
