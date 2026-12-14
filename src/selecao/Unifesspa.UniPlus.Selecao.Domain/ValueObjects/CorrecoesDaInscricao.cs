namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

public sealed class CorrecoesDaInscricao
{
    private readonly Guid _inscricaoId;
    private readonly Dictionary<string, Guid> _preenchimentos;
    private readonly Dictionary<Guid, CorrecaoPendente> _correcoes;
    private readonly List<CorrecaoPendente> _novas = [];
    private readonly HashSet<CorrecaoPendente> _alteradas = [];

    public CorrecoesDaInscricao(Guid inscricaoId, IReadOnlyDictionary<string, Guid> preenchimentos, IEnumerable<CorrecaoPendente> correcoes)
    {
        ArgumentNullException.ThrowIfNull(preenchimentos);
        ArgumentNullException.ThrowIfNull(correcoes);
        _inscricaoId = inscricaoId;
        _preenchimentos = new Dictionary<string, Guid>(preenchimentos, StringComparer.Ordinal);
        _correcoes = correcoes.ToDictionary(static correcao => correcao.PreenchimentoId);
        if (_preenchimentos.Values.Distinct().Count() != _preenchimentos.Count ||
            _correcoes.Values.Any(correcao => correcao.InscricaoId != inscricaoId || !_preenchimentos.ContainsValue(correcao.PreenchimentoId)))
            throw new ArgumentException("As correções devem pertencer aos preenchimentos da inscrição.", nameof(correcoes));
    }

    public IReadOnlyCollection<CorrecaoPendente> Todas => Array.AsReadOnly(_correcoes.Values.ToArray());
    public IReadOnlyCollection<CorrecaoPendente> Novas => _novas.AsReadOnly();
    public IReadOnlyCollection<CorrecaoPendente> Alteradas => Array.AsReadOnly(_alteradas.ToArray());

    public bool RecebeCorrecao(string formularioCodigo) => _preenchimentos.ContainsKey(formularioCodigo);

    public void ConsumirNoEnvio(CorrecaoPendente correcao)
    {
        ArgumentNullException.ThrowIfNull(correcao);
        if (!_correcoes.TryGetValue(correcao.PreenchimentoId, out CorrecaoPendente? existente) || existente != correcao)
            throw new ArgumentException("A correção não pertence à inscrição.", nameof(correcao));
        correcao.ConsumirNoEnvio();
        if (!_novas.Contains(correcao)) _alteradas.Add(correcao);
    }

    public CorrecoesDaInscricao SomenteDosFormularios(IReadOnlyCollection<string> formulariosCodigos)
    {
        ArgumentNullException.ThrowIfNull(formulariosCodigos);
        Dictionary<string, Guid> selecionados = new(StringComparer.Ordinal);
        foreach (string codigo in formulariosCodigos)
        {
            if (!_preenchimentos.TryGetValue(codigo, out Guid preenchimentoId))
                throw new ArgumentException($"O formulário {codigo} não pertence aos preenchimentos da inscrição.", nameof(formulariosCodigos));
            selecionados[codigo] = preenchimentoId;
        }
        return new CorrecoesDaInscricao(_inscricaoId, selecionados,
            _correcoes.Values.Where(correcao => selecionados.ContainsValue(correcao.PreenchimentoId)));
    }

    public CorrecaoPendente DoFormulario(string formularioCodigo, FormularioDaInscricao enviado)
    {
        ArgumentNullException.ThrowIfNull(enviado);
        Guid preenchimentoId = _preenchimentos[formularioCodigo];
        if (_correcoes.TryGetValue(preenchimentoId, out CorrecaoPendente? correcao)) return correcao;
        return Criar(preenchimentoId, ParteEnviada(formularioCodigo, enviado));
    }

    public void MarcarRetirada(string formularioCodigo, Guid arquivoId, FormularioDaInscricao enviado)
    {
        CorrecaoPendente correcao = DoFormulario(formularioCodigo, enviado);
        if (correcao.ArquivosRetirados.Contains(arquivoId)) return;
        correcao.MarcarRetirada(arquivoId);
        if (!_novas.Contains(correcao)) _alteradas.Add(correcao);
    }

    private static FormularioDaInscricao ParteEnviada(string codigo, FormularioDaInscricao formulario) =>
        formulario.ParteDoFormulario(codigo, codigo == formulario.FormulariosDasRespostas.FormularioDoDado(ConjuntoBasicoDaInscricao.Cpf));

    private CorrecaoPendente Criar(Guid preenchimentoId, FormularioDaInscricao parte)
    {
        CorrecaoPendente correcao = CorrecaoPendente.Criar(_inscricaoId, preenchimentoId, parte);
        _correcoes.Add(preenchimentoId, correcao);
        _novas.Add(correcao);
        return correcao;
    }
}
