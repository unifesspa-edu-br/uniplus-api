namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Entities;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Ordenacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class PreenchimentoDasVagas : EntityBase, IParteDoProcesso
{
    private readonly List<PosicaoDaOrdemDeOcupacao> _ordemDeOcupacao = [];
    private readonly List<LinhaDeRemanejamento> _linhas = [];
    public Guid ProcessoSeletivoId { get; private set; }
    public ReferenciaRegra RegraDeOcupacao { get; private set; } = null!;
    public ReferenciaRegra RegraDoQuadro { get; private set; } = null!;
    public ReferenciaRegra? RegraDoMomento { get; private set; }
    public IReadOnlyList<PosicaoDaOrdemDeOcupacao> OrdemDeOcupacao => _ordemDeOcupacao.OrderBy(item => item.Posicao).ToList().AsReadOnly();
    public IReadOnlyList<LinhaDeRemanejamento> Linhas => _linhas.OrderBy(item => item.Posicao).ToList().AsReadOnly();

    private PreenchimentoDasVagas() { }

    public static Result<PreenchimentoDasVagas> Criar(
        ReferenciaRegra? regraDeOcupacao, ReferenciaRegra? regraDoQuadro, ReferenciaRegra? regraDoMomento,
        IReadOnlyList<string?>? ordemDeOcupacao,
        IReadOnlyList<(string? ModalidadeCodigo, IReadOnlyList<string?>? Destinos)>? quadroDeRemanejamento)
    {
        List<FieldError> erros = Validar(regraDeOcupacao, regraDoQuadro, ordemDeOcupacao, quadroDeRemanejamento);
        if (erros.Count > 0)
        {
            return Result<PreenchimentoDasVagas>.ValidationFailure(erros);
        }

        PreenchimentoDasVagas preenchimento = new() { RegraDeOcupacao = regraDeOcupacao!, RegraDoQuadro = regraDoQuadro!, RegraDoMomento = regraDoMomento };
        preenchimento.AdicionarItens(ordemDeOcupacao ?? [], quadroDeRemanejamento ?? []);
        return Result<PreenchimentoDasVagas>.Success(preenchimento);
    }

    private void AdicionarItens(IReadOnlyList<string?> ordem, IReadOnlyList<(string? ModalidadeCodigo, IReadOnlyList<string?>? Destinos)> quadro)
    {
        for (int indice = 0; indice < ordem.Count; indice++)
        {
            _ordemDeOcupacao.Add(new PosicaoDaOrdemDeOcupacao(Id, indice + 1, ordem[indice]!));
        }

        for (int indice = 0; indice < quadro.Count; indice++)
        {
            _linhas.Add(new LinhaDeRemanejamento(Id, indice + 1, quadro[indice].ModalidadeCodigo!, quadro[indice].Destinos));
        }
    }

    private static List<FieldError> Validar(ReferenciaRegra? ocupacao, ReferenciaRegra? quadro,
        IReadOnlyList<string?>? ordem, IReadOnlyList<(string? ModalidadeCodigo, IReadOnlyList<string?>? Destinos)>? linhas)
    {
        List<FieldError> erros = [];
        ValidarObrigatorios(ocupacao, quadro, ordem, linhas, erros);
        ValidarOrdem(ordem, erros);
        ValidarLinhas(linhas, erros);
        return erros;
    }

    private static void ValidarObrigatorios(ReferenciaRegra? ocupacao, ReferenciaRegra? quadro,
        IReadOnlyList<string?>? ordem, IReadOnlyList<(string? ModalidadeCodigo, IReadOnlyList<string?>? Destinos)>? linhas, List<FieldError> erros)
    {
        ValidarRegraDeOcupacao(ocupacao, erros);
        ValidarRegraDoQuadro(quadro, erros);
        ValidarOrdemObrigatoria(ordem, erros);
        ValidarQuadroObrigatorio(linhas, erros);
    }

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

    private static void ValidarQuadroObrigatorio(IReadOnlyList<(string? ModalidadeCodigo, IReadOnlyList<string?>? Destinos)>? linhas, List<FieldError> erros)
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

    private static void ValidarLinhas(IReadOnlyList<(string? ModalidadeCodigo, IReadOnlyList<string?>? Destinos)>? linhas, List<FieldError> erros)
    {
        if (linhas is null) return;
        HashSet<string> encontrados = new(StringComparer.Ordinal);
        for (int indice = 0; indice < linhas.Count; indice++)
        {
            string campo = $"quadroDeRemanejamento[{indice}]";
            string? codigo = linhas[indice].ModalidadeCodigo;
            bool valido = ValidarCodigo(codigo, campo + ".modalidadeCodigo", erros);
            if (valido) ValidarLinhaRepetida(codigo!, campo + ".modalidadeCodigo", encontrados, erros);
            ValidarDestinos(codigo, valido, linhas[indice].Destinos, campo, erros);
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
        if (FormatoDoCodigo.TemFormatoValido(codigo, 60)) return true;
        Adicionar(erros, campo, PreenchimentoDasVagasErrorCodes.CodigoDeModalidadeInvalido, "Código de modalidade inválido.");
        return false;
    }

    private static void Adicionar(List<FieldError> erros, string campo, string codigo, string mensagem) =>
        erros.AddRange(CausasDaRecusa.Da(new DomainError(codigo, mensagem), campo));

    void IParteDoProcesso.VincularProcesso(Guid processoSeletivoId) => ProcessoSeletivoId = processoSeletivoId;
}
