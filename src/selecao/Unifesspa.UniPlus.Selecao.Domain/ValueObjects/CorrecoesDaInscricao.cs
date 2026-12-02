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

    public IReadOnlyCollection<CorrecaoPendente> Novas => _novas.AsReadOnly();
    public IReadOnlyCollection<CorrecaoPendente> Alteradas => Array.AsReadOnly(_alteradas.ToArray());

    public FormularioDaInscricao Sobre(FormularioDaInscricao enviado)
    {
        ArgumentNullException.ThrowIfNull(enviado);
        FormularioDaInscricao visao = enviado;
        foreach ((string codigo, Guid preenchimentoId) in _preenchimentos)
            if (_correcoes.TryGetValue(preenchimentoId, out CorrecaoPendente? correcao))
                visao = visao.ComParte(correcao.Formulario, codigo);
        return visao;
    }

    public void Distribuir(FormularioDaInscricao editado, FormularioDaInscricao enviado)
    {
        ArgumentNullException.ThrowIfNull(editado);
        ArgumentNullException.ThrowIfNull(enviado);
        string? formularioDoCpf = enviado.FormulariosDasRespostas.FormularioDoDado(ConjuntoBasicoDaInscricao.Cpf);
        foreach ((string codigo, Guid preenchimentoId) in _preenchimentos)
        {
            FormularioDaInscricao parte = editado.ParteDoFormulario(codigo, codigo == formularioDoCpf);
            if (_correcoes.TryGetValue(preenchimentoId, out CorrecaoPendente? correcao)) Atualizar(correcao, parte);
            else if (!parte.Equals(enviado.ParteDoFormulario(codigo, codigo == formularioDoCpf))) Criar(preenchimentoId, parte);
        }
    }

    private void Atualizar(CorrecaoPendente correcao, FormularioDaInscricao parte)
    {
        if (correcao.Formulario.Equals(parte)) return;
        correcao.TrocarFormulario(parte);
        if (!_novas.Contains(correcao)) _alteradas.Add(correcao);
    }

    private void Criar(Guid preenchimentoId, FormularioDaInscricao parte)
    {
        CorrecaoPendente correcao = CorrecaoPendente.Criar(_inscricaoId, preenchimentoId, parte);
        _correcoes.Add(preenchimentoId, correcao);
        _novas.Add(correcao);
    }
}
