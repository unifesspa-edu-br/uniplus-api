namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// A cópia de uma fase pelo leitor de dados já gravados, com a mesma identidade e uma única diferença: o estado que a gravação
/// recusa só chega ao processo assim, e é ele que a conferência de publicação precisa recusar. Sem diferença, a cópia é igual à fase.
/// </summary>
internal sealed class FaseReidratadaBuilder
{
    private readonly FaseCronograma _fase;
    private DateTimeOffset? _inicio;
    private DateTimeOffset? _fim;
    private IReadOnlyList<ProdutoDaFase> _produtos;
    private IReadOnlyList<string?> _tiposDeDecisao;
    private IReadOnlyList<BancaRequerida> _bancas;
    private IReadOnlyList<string>? _assinantes;
    private RegraRecursoFase? _regraRecurso;

    private FaseReidratadaBuilder(FaseCronograma fase)
    {
        _fase = fase;
        _inicio = fase.Inicio;
        _fim = fase.Fim;
        _produtos = [.. fase.Produtos];
        _tiposDeDecisao = [.. fase.TiposDeDecisao.Select(static tipo => tipo.Codigo())];
        _bancas = [.. fase.BancasRequeridas];
        _assinantes = fase.Assinantes?.Codigos;
        _regraRecurso = fase.RegraRecurso;
    }

    internal static FaseReidratadaBuilder De(FaseCronograma fase)
    {
        ArgumentNullException.ThrowIfNull(fase);

        return new(fase);
    }

    internal FaseReidratadaBuilder ComPeriodo(DateTimeOffset? inicio, DateTimeOffset? fim)
    {
        _inicio = inicio;
        _fim = fim;

        return this;
    }

    /// <summary>Sem produto, a regra de recurso da fase fica sem o resultado preliminar em que o prazo ancora.</summary>
    internal FaseReidratadaBuilder SemProdutos()
    {
        _produtos = [];

        return this;
    }

    internal FaseReidratadaBuilder SemRegraDeRecurso()
    {
        _regraRecurso = null;
        return this;
    }

    internal FaseReidratadaBuilder ComTiposDeDecisao(params TipoMotivoDeDecisao[] tipos)
    {
        _tiposDeDecisao = [.. tipos.Select(static tipo => tipo.Codigo())];

        return this;
    }

    internal FaseReidratadaBuilder SemBancasExigidas()
    {
        _bancas = [];

        return this;
    }

    internal FaseReidratadaBuilder ComBancas(params BancaRequerida[] bancas)
    {
        _bancas = bancas;
        return this;
    }

    internal FaseReidratadaBuilder ComAssinantes(params string[] assinantes)
    {
        _assinantes = assinantes;
        return this;
    }

    // A reidratação recusa a âncora sem produto; a fase que o documento entrega sem produto passa pela adoção, que não a confere.
    internal FaseCronograma Montar() => _produtos.Count == 0 && _regraRecurso is not null ? Adotar() : Reidratar();

    private FaseCronograma Reidratar() =>
        FaseCronograma.Reidratar(_fase.Chave, _fase.Id, Origem(), Decisoes(), Publicacoes(), _bancas, _assinantes);

    private FaseCronograma Adotar() =>
        FaseCronograma.Adotar(_fase.Chave, Origem(), Decisoes(), Publicacoes(), _bancas, _assinantes);

    private OrigemDoTipoDeFase Origem() => new(
        _fase.TipoFaseOrigemId, _fase.Codigo, _fase.OrigemData, _fase.AgrupaEtapas, _fase.PermitePedidoDeReenvio,
        _fase.ColetaInscricao, _fase.ColetaSolicitacaoIsencao, _fase.OrganizadaEmChamadas)
    { Nome = _fase.TipoFaseNome };

    private DecisoesDeCronogramaDaFase Decisoes() =>
        new(_fase.Ordem, _inicio, _fim, _fase.UnidadeResponsavel) { NoMesmoMomentoDaAnterior = _fase.NoMesmoMomentoDaAnterior };

    private PublicacoesDaFase Publicacoes() =>
        new(_produtos, _regraRecurso, _tiposDeDecisao, _fase.RegraDeHomologacao);
}
