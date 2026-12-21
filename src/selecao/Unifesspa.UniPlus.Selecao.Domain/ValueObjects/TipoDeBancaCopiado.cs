namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

/// <summary>
/// O que a banca guarda do tipo de banca de que foi criada: o tipo, o nome do cadastro, o papel, as duas marcas e os tipos de
/// decisão que o tipo julga. É copiado do cadastro quando a banca nasce ou troca de tipo e se mantém enquanto o tipo dela não
/// muda; cada banca é julgada pela própria cópia, e só o nome é recopiado do cadastro ao congelar.
/// </summary>
public sealed record TipoDeBancaCopiado
{
    public const int NomeMaxLength = 200;

    private readonly List<TipoMotivoDeDecisao> _tiposDeDecisaoJulgados = [];

    // Leitura pelo EF Core, que preenche as propriedades e o campo da lista.
    private TipoDeBancaCopiado()
    {
    }

    /// <exception cref="ArgumentException">O id de origem ou o nome faltam.</exception>
    public TipoDeBancaCopiado(
        Guid origemId,
        TipoDeBanca codigo,
        string nome,
        PapelDaBanca papel,
        bool exigeDuasOuMaisBancas,
        bool encerraRecursoNaPrimeiraInstancia,
        IEnumerable<TipoMotivoDeDecisao> tiposDeDecisaoJulgados)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(nome);
        ArgumentNullException.ThrowIfNull(tiposDeDecisaoJulgados);
        if (origemId == Guid.Empty)
        {
            throw new ArgumentException("O id de origem do tipo de banca é obrigatório.", nameof(origemId));
        }

        OrigemId = origemId;
        Codigo = codigo;
        Nome = nome.Trim();
        Papel = papel;
        ExigeDuasOuMaisBancas = exigeDuasOuMaisBancas;
        EncerraRecursoNaPrimeiraInstancia = encerraRecursoNaPrimeiraInstancia;
        _tiposDeDecisaoJulgados.AddRange(tiposDeDecisaoJulgados.Distinct().OrderBy(static tipo => tipo.Codigo(), StringComparer.Ordinal));
    }

    internal TipoDeBancaCopiado ComONomeDoCadastro(IReadOnlyDictionary<Guid, string> nomes) =>
        !nomes.TryGetValue(OrigemId, out string? nome) || nome == Nome || string.IsNullOrWhiteSpace(nome) || nome.Trim().Length > NomeMaxLength
            ? this : new(OrigemId, Codigo, nome, Papel, ExigeDuasOuMaisBancas, EncerraRecursoNaPrimeiraInstancia, _tiposDeDecisaoJulgados);

    internal TipoDeBancaCopiado NovaCopia() => new(
        OrigemId, Codigo, Nome, Papel, ExigeDuasOuMaisBancas, EncerraRecursoNaPrimeiraInstancia, _tiposDeDecisaoJulgados);

    /// <summary>O id do tipo de banca no cadastro, no momento da cópia.</summary>
    public Guid OrigemId { get; }

    /// <summary>O tipo do vocabulário, que é a chave natural da banca.</summary>
    public TipoDeBanca Codigo { get; }

    /// <summary>O nome do tipo no cadastro, que o cliente exibe como veio; as mensagens usam o rótulo do tipo.</summary>
    public string Nome { get; } = string.Empty;

    /// <summary>O que as bancas do tipo fazem no processo.</summary>
    public PapelDaBanca Papel { get; }

    /// <summary>O tipo só vale com duas ou mais bancas no mesmo lugar.</summary>
    public bool ExigeDuasOuMaisBancas { get; }

    /// <summary>O recurso do que o tipo avalia termina na primeira instância.</summary>
    public bool EncerraRecursoNaPrimeiraInstancia { get; }

    /// <summary>Os tipos de decisão que o tipo julga, em ordem alfabética ordinal do código e sem repetição.</summary>
    public IReadOnlyList<TipoMotivoDeDecisao> TiposDeDecisaoJulgados => _tiposDeDecisaoJulgados.AsReadOnly();

    /// <summary>Se a banca atribui a nota ou o parecer do que avalia.</summary>
    public bool AvaliaOMerito => Papel == PapelDaBanca.AvaliaOMerito;

    /// <summary>Se o papel da banca julga recurso.</summary>
    public bool JulgaRecurso => PapeisQueJulgamRecurso.Contem(Papel);

    /// <summary>Se o papel da banca é o de julgar o recurso em 1ª instância: ordena quem julga essa instância e diz quais etapas a banca dedicada julga para o mínimo de integrantes.</summary>
    public bool JulgaAPrimeiraInstancia => Papel == PapelDaBanca.JulgaAPrimeiraInstancia;

    /// <summary>Se o papel da banca é o de julgar o recurso em 2ª instância: ela não entra na ordem de quem julga a 1ª instância.</summary>
    public bool JulgaASegundaInstancia => Papel == PapelDaBanca.JulgaASegundaInstancia;

    /// <summary>
    /// Se a banca é avaliadora do tipo de decisão: o papel avalia o mérito e o tipo de decisão está entre os que o tipo julga. É o
    /// único critério de quem avaliou um item, para quem julga o recurso dele e para a exigência da banca de cada decisão.
    /// </summary>
    public bool AvaliaODecisao(TipoMotivoDeDecisao tipoDeDecisao) =>
        AvaliaOMerito && _tiposDeDecisaoJulgados.Contains(tipoDeDecisao);

    /// <inheritdoc />
    public bool Equals(TipoDeBancaCopiado? outro) =>
        outro is not null
        && OrigemId == outro.OrigemId
        && Codigo == outro.Codigo
        && string.Equals(Nome, outro.Nome, StringComparison.Ordinal)
        && Papel == outro.Papel
        && ExigeDuasOuMaisBancas == outro.ExigeDuasOuMaisBancas
        && EncerraRecursoNaPrimeiraInstancia == outro.EncerraRecursoNaPrimeiraInstancia
        && _tiposDeDecisaoJulgados.SequenceEqual(outro._tiposDeDecisaoJulgados);

    /// <inheritdoc />
    public override int GetHashCode()
    {
        HashCode hash = new();
        hash.Add(OrigemId);
        hash.Add(Codigo);
        hash.Add(Nome, StringComparer.Ordinal);
        hash.Add(Papel);
        hash.Add(ExigeDuasOuMaisBancas);
        hash.Add(EncerraRecursoNaPrimeiraInstancia);
        _tiposDeDecisaoJulgados.ForEach(tipo => hash.Add(tipo));
        return hash.ToHashCode();
    }
}
