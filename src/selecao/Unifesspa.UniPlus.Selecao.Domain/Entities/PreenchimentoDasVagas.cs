namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Entities;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Ordenacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class PreenchimentoDasVagas : EntityBase, IParteDoProcesso
{
    /// <summary>Comprimento máximo do código da modalidade.</summary>
    public const int CodigoDaModalidadeMaxLength = 60;

    private readonly List<PosicaoDaOrdemDeOcupacao> _ordemDeOcupacao = [];
    private readonly List<LinhaDeRemanejamento> _linhas = [];
    public Guid ProcessoSeletivoId { get; private set; }
    public ReferenciaRegra RegraDeOcupacao { get; private set; } = null!;
    public ReferenciaRegra RegraDoQuadro { get; private set; } = null!;
    public ReferenciaRegra? RegraDoMomento { get; private set; }
    public IReadOnlyList<PosicaoDaOrdemDeOcupacao> OrdemDeOcupacao => _ordemDeOcupacao.OrderBy(item => item.Posicao).ToList().AsReadOnly();
    public IReadOnlyList<LinhaDeRemanejamento> Linhas => _linhas.OrderBy(item => item.Posicao).ToList().AsReadOnly();

    private PreenchimentoDasVagas() { }

    public static FormaDoPreenchimento ConferirForma(PreenchimentoDeclarado declarado)
    {
        ArgumentNullException.ThrowIfNull(declarado);
        List<FieldError> recusas = [];
        if (declarado.Ocupacao is null) ValidarRegraDeOcupacao(null, recusas);
        if (declarado.Quadro is null) ValidarRegraDoQuadro(null, recusas);
        IReadOnlyList<LinhaDeclarada?>? linhas = declarado.Linhas;
        ValidarOrdemObrigatoria(declarado.Ordem, recusas);
        ValidarQuadroObrigatorio(linhas, recusas);
        ValidarOrdem(declarado.Ordem, recusas);
        ValidarLinhas(linhas, recusas);
        return new FormaDoPreenchimento(recusas, MontarItens(declarado, recusas));
    }

    private static ItensAceitosDoPreenchimento MontarItens(PreenchimentoDeclarado declarado, List<FieldError> recusas)
    {
        IReadOnlyList<ItemAceito> ordem = AceitarItens(declarado.Ordem, "ordemDeOcupacao", recusas);
        List<LinhaAceita> linhas = [];
        for (int indice = 0; indice < (declarado.Linhas?.Count ?? 0); indice++)
        {
            LinhaDeclarada? linha = declarado.Linhas![indice];
            string campo = $"quadroDeRemanejamento[{indice}]";
            if (TemRecusa(recusas, campo + ".modalidadeCodigo") || linha?.ModalidadeCodigo is null) continue;
            linhas.Add(new LinhaAceita(indice, linha.ModalidadeCodigo, AceitarItens(linha.Destinos, campo + ".destinos", recusas), !TemRecusa(recusas, campo)));
        }
        return new ItensAceitosDoPreenchimento(ordem, !TemRecusa(recusas, "ordemDeOcupacao"), linhas, !TemRecusa(recusas, "quadroDeRemanejamento"));
    }

    private static List<ItemAceito> AceitarItens(IReadOnlyList<string?>? codigos, string campo, List<FieldError> recusas)
    {
        List<ItemAceito> itens = [];
        for (int indice = 0; indice < (codigos?.Count ?? 0); indice++)
        {
            if (!TemRecusa(recusas, $"{campo}[{indice}]") && codigos![indice] is string codigo)
                itens.Add(new ItemAceito(indice, codigo));
        }
        return itens;
    }

    private static bool TemRecusa(List<FieldError> recusas, string campo) => recusas.Any(recusa =>
        recusa.Field == campo || (recusa.Field?.StartsWith(campo + ".", StringComparison.Ordinal) ?? false)
        || (recusa.Field?.StartsWith(campo + "[", StringComparison.Ordinal) ?? false));

    internal static PreenchimentoDasVagas Criar(ReferenciaRegra ocupacao, ReferenciaRegra quadro,
        ReferenciaRegra? momento, ItensAceitosDoPreenchimento itens)
    {
        PreenchimentoDasVagas preenchimento = new() { RegraDeOcupacao = ocupacao, RegraDoQuadro = quadro, RegraDoMomento = momento };
        foreach (ItemAceito item in itens.Ordem)
            preenchimento._ordemDeOcupacao.Add(new PosicaoDaOrdemDeOcupacao(preenchimento.Id, item.Indice + 1, item.Codigo));
        foreach (LinhaAceita linha in itens.Linhas)
            preenchimento._linhas.Add(new LinhaDeRemanejamento(preenchimento.Id, linha.Indice + 1, linha.Codigo, linha.Destinos.Select(destino => (string?)destino.Codigo).ToList()));
        return preenchimento;
    }

    public ItensAceitosDoPreenchimento ItensAceitos() => new(
        OrdemDeOcupacao.Select(item => new ItemAceito(item.Posicao - 1, item.ModalidadeCodigo)).ToList(), true,
        Linhas.Select(linha => new LinhaAceita(linha.Posicao - 1, linha.ModalidadeCodigo,
            linha.Destinos.Select(destino => new ItemAceito(destino.Ordem - 1, destino.ModalidadeCodigo)).ToList(), true)).ToList(), true);

    private static void ValidarRegraDeOcupacao(ReferenciaRegra? regra, List<FieldError> erros)
    {
        if (regra is null) Adicionar(erros, "regraDeOcupacao", PreenchimentoDasVagasErrorCodes.RegraDeOcupacaoObrigatoria, "Informe a regra de ocupação. Escolha no catálogo a regra da ordem de ocupação das modalidades.");
    }

    private static void ValidarRegraDoQuadro(ReferenciaRegra? regra, List<FieldError> erros)
    {
        if (regra is null) Adicionar(erros, "regraDoQuadroDeRemanejamento", PreenchimentoDasVagasErrorCodes.RegraDoQuadroObrigatoria, "Informe a regra do quadro de remanejamento. Escolha no catálogo a regra do quadro de remanejamento.");
    }

    private static void ValidarOrdemObrigatoria(IReadOnlyList<string?>? ordem, List<FieldError> erros)
    {
        if (ordem is null || ordem.Count == 0) Adicionar(erros, "ordemDeOcupacao", PreenchimentoDasVagasErrorCodes.OrdemDeOcupacaoObrigatoria, "Lista ausente ou vazia não declara a ordem de ocupação.");
    }

    private static void ValidarQuadroObrigatorio(IReadOnlyList<LinhaDeclarada?>? linhas, List<FieldError> erros)
    {
        if (linhas is null || linhas.Count == 0) Adicionar(erros, "quadroDeRemanejamento", PreenchimentoDasVagasErrorCodes.QuadroDeRemanejamentoObrigatorio, "Lista ausente ou vazia não declara o quadro de remanejamento.");
    }

    private static void ValidarOrdem(IReadOnlyList<string?>? ordem, List<FieldError> erros)
    {
        if (ordem is null) return;
        HashSet<string> encontrados = new(StringComparer.Ordinal);
        for (int indice = 0; indice < ordem.Count; indice++)
        {
            string campo = $"ordemDeOcupacao[{indice}]";
            if (ValidarCodigo(ordem[indice], campo, erros)) ValidarModalidadeRepetida(ordem[indice]!, campo, encontrados, erros);
        }
    }

    private static void ValidarLinhas(IReadOnlyList<LinhaDeclarada?>? linhas, List<FieldError> erros)
    {
        if (linhas is null) return;
        HashSet<string> encontrados = new(StringComparer.Ordinal);
        for (int indice = 0; indice < linhas.Count; indice++)
        {
            string campo = $"quadroDeRemanejamento[{indice}]";
            string? codigo = linhas[indice]?.ModalidadeCodigo;
            bool valido = ValidarCodigo(codigo, campo + ".modalidadeCodigo", erros);
            if (valido) ValidarLinhaRepetida(codigo!, campo + ".modalidadeCodigo", encontrados, erros);
            ValidarDestinos(codigo, valido, linhas[indice]?.Destinos, campo, erros);
        }
    }

    private static void ValidarDestinos(string? modalidade, bool modalidadeValida, IReadOnlyList<string?>? destinos, string campo, List<FieldError> erros)
    {
        if (destinos is null) return;
        HashSet<string> encontrados = new(StringComparer.Ordinal);
        for (int indice = 0; indice < destinos.Count; indice++)
        {
            string campoDestino = $"{campo}.destinos[{indice}]";
            string? codigo = destinos[indice];
            if (!ValidarCodigo(codigo, campoDestino, erros)) continue;
            ValidarDestinoRepetido(codigo!, campoDestino, encontrados, erros);
            if (modalidadeValida) ValidarDestinoIgualAModalidade(modalidade!, codigo!, campoDestino, erros);
        }
    }

    private static void ValidarModalidadeRepetida(string codigo, string campo, HashSet<string> encontrados, List<FieldError> erros)
    {
        if (!encontrados.Add(codigo)) Adicionar(erros, campo, PreenchimentoDasVagasErrorCodes.ModalidadeRepetidaNaOrdem, "A modalidade aparece mais de uma vez na ordem de ocupação.");
    }

    private static void ValidarLinhaRepetida(string codigo, string campo, HashSet<string> encontrados, List<FieldError> erros)
    {
        if (!encontrados.Add(codigo)) Adicionar(erros, campo, PreenchimentoDasVagasErrorCodes.LinhaRepetida, "A modalidade aparece mais de uma vez no quadro.");
    }

    private static void ValidarDestinoRepetido(string codigo, string campo, HashSet<string> encontrados, List<FieldError> erros)
    {
        if (!encontrados.Add(codigo)) Adicionar(erros, campo, PreenchimentoDasVagasErrorCodes.DestinoRepetido, "O destino aparece mais de uma vez na linha.");
    }

    private static void ValidarDestinoIgualAModalidade(string modalidade, string destino, string campo, List<FieldError> erros)
    {
        if (string.Equals(modalidade, destino, StringComparison.Ordinal)) Adicionar(erros, campo, PreenchimentoDasVagasErrorCodes.DestinoIgualAModalidade, "A modalidade não pode ser destino dela mesma.");
    }

    private static bool ValidarCodigo(string? codigo, string campo, List<FieldError> erros)
    {
        if (FormatoDoCodigo.TemFormatoValido(codigo, CodigoDaModalidadeMaxLength)) return true;
        Adicionar(erros, campo, PreenchimentoDasVagasErrorCodes.CodigoDeModalidadeInvalido, "Código de modalidade inválido.");
        return false;
    }

    private static void Adicionar(List<FieldError> erros, string campo, string codigo, string mensagem) =>
        erros.AddRange(CausasDaRecusa.Da(new DomainError(codigo, mensagem), campo));

    void IParteDoProcesso.VincularProcesso(Guid processoSeletivoId) => ProcessoSeletivoId = processoSeletivoId;
}
