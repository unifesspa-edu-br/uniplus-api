namespace Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal sealed class DesignacoesDaBanca(IEnumerable<DesignacaoNaBanca> designacoes)
{
    private readonly List<DesignacaoNaBanca> _designacoes = [.. designacoes];

    public IReadOnlyList<DesignacaoNaBanca> Itens => _designacoes.AsReadOnly();

    /// <summary>As linhas ainda sem designação, na ordem em que foram incluídas.</summary>
    public IReadOnlyList<DesignacaoNaBanca> EmMontagem =>
        [.. _designacoes.Where(d => !d.FoiDesignada).OrderBy(d => d.CreatedAt).ThenBy(d => d.Id)];

    /// <summary>As linhas em montagem mais as registradas que ainda compõem a banca no instante.</summary>
    public IReadOnlyList<DesignacaoNaBanca> Conjunto(DateTimeOffset instante) =>
        [.. _designacoes.Where(d => d.CompoeAComposicaoEm(instante)).OrderBy(d => d.CreatedAt).ThenBy(d => d.Id)];

    public Result<DesignacaoNaBanca> Incluir(Guid bancaId, PessoaDaBanca pessoa, TitularidadeNaBanca titularidade,
        FuncaoNaBanca funcao, DateTimeOffset inicio, DateTimeOffset? fim)
    {
        List<FieldError> erros = Conferir(pessoa, titularidade, funcao, inicio, fim);
        if (erros.Count > 0) { return Result<DesignacaoNaBanca>.ValidationFailure(erros); }
        DesignacaoNaBanca designacao = DesignacaoNaBanca.Criar(bancaId, pessoa, titularidade, funcao, inicio, fim);
        _designacoes.Add(designacao);
        return Result<DesignacaoNaBanca>.Success(designacao);
    }

    public List<FieldError> Conferir(PessoaDaBanca? pessoa, TitularidadeNaBanca? titularidade,
        FuncaoNaBanca? funcao, DateTimeOffset? inicio, DateTimeOffset? fim)
    {
        List<FieldError> erros = [.. ConferirCodigos(titularidade, funcao)];
        if (inicio is not DateTimeOffset original) { return erros; }
        DateTimeOffset comeco = JanelaDeTempo.EmUtc(original)!.Value;
        fim = JanelaDeTempo.EmUtc(fim);
        if (!DesignacaoNaBanca.VigenciaValida(comeco, fim)) { erros.Add(new(null, ComposicaoDaBancaErrors.VigenciaInvalida())); return erros; }
        DesignacaoNaBanca? repetida = pessoa is null ? null : _designacoes.Find(d => RepetidaDe(d, pessoa, comeco, fim));
        if (repetida is not null) { erros.Add(new(null, ComposicaoDaBancaErrors.PessoaRepetidaNaComposicao(repetida.Id))); }
        return erros;
    }

    private static IEnumerable<FieldError> ConferirCodigos(TitularidadeNaBanca? titularidade, FuncaoNaBanca? funcao)
    {
        if (titularidade is null) { yield return new("titularidade", ComposicaoDaBancaErrors.TitularidadeDesconhecida()); }
        if (funcao is null) { yield return new("funcao", ComposicaoDaBancaErrors.FuncaoDesconhecida()); }
        if (titularidade is TitularidadeNaBanca t && funcao is FuncaoNaBanca f && !DesignacaoNaBanca.FuncaoCompativel(t, f))
        {
            yield return new(null, ComposicaoDaBancaErrors.FuncaoIncompativel());
        }
    }

    private static bool RepetidaDe(DesignacaoNaBanca d, PessoaDaBanca pessoa, DateTimeOffset inicio, DateTimeOffset? fim) =>
        d.RevogadaEm is null && d.Pessoa.Emissor == pessoa.Emissor && d.Pessoa.ContaId == pessoa.ContaId && Sobrepoe(d, inicio, fim);

    private static bool Sobrepoe(DesignacaoNaBanca designacao, DateTimeOffset inicio, DateTimeOffset? fim) =>
        (fim is null || designacao.VigenteDe < fim) && (designacao.VigenteAte is null || inicio < designacao.VigenteAte);

    public Result<DesignacaoNaBanca> Retirar(Guid id)
    {
        DesignacaoNaBanca? designacao = _designacoes.Find(d => d.Id == id);
        if (designacao is null) { return Result<DesignacaoNaBanca>.Failure(ComposicaoDaBancaErrors.DesignacaoNaoEncontrada(id)); }
        if (designacao.FoiDesignada) { return Result<DesignacaoNaBanca>.Failure(ComposicaoDaBancaErrors.DesignacaoJaRegistrada(id)); }
        _designacoes.Remove(designacao);
        return Result<DesignacaoNaBanca>.Success(designacao);
    }

    public Result Revogar(Guid designacaoId, PessoaDaBanca autora, DateTimeOffset instante)
    {
        DesignacaoNaBanca? designacao = _designacoes.Find(d => d.Id == designacaoId);
        return designacao is null ? Result.Failure(ComposicaoDaBancaErrors.DesignacaoNaoEncontrada(designacaoId)) :
            designacao.Revogar(autora, instante);
    }
}
