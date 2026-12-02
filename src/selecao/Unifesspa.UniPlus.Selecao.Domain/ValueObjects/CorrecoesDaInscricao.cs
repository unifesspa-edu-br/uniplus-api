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
    private readonly HashSet<string> _formulariosComConteudoAlterado = new(StringComparer.Ordinal);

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

    public IReadOnlySet<string> FormulariosComConteudoAlterado => _formulariosComConteudoAlterado.ToHashSet(StringComparer.Ordinal);

    public bool RecebeCorrecao(string formularioCodigo) => _preenchimentos.ContainsKey(formularioCodigo);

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

    public FormularioDaInscricao Sobre(FormularioDaInscricao enviado)
    {
        ArgumentNullException.ThrowIfNull(enviado);
        FormularioDaInscricao visao = enviado;
        foreach ((string codigo, Guid preenchimentoId) in _preenchimentos)
            if (_correcoes.TryGetValue(preenchimentoId, out CorrecaoPendente? correcao))
                visao = visao.ComParte(correcao.Formulario, codigo);
        return visao.SemDerivadosDe(RespostasAlteradas(enviado, visao));
    }

    private static HashSet<string> RespostasAlteradas(FormularioDaInscricao enviado, FormularioDaInscricao visao) =>
        new ComparacaoDoConteudoDaInscricao(visao.DefinicoesDasRespostas)
            .RespostasAlteradas(enviado.Preenchimento.Respostas, visao.Preenchimento.Respostas);

    public void Distribuir(FormularioDaInscricao editado, FormularioDaInscricao enviado)
    {
        ArgumentNullException.ThrowIfNull(editado);
        ArgumentNullException.ThrowIfNull(enviado);
        foreach (string codigo in editado.FormulariosDasRespostas.FasesDosFormularios.Keys)
        {
            if (!_preenchimentos.TryGetValue(codigo, out Guid preenchimentoId))
                throw new InvalidOperationException($"Inscrição enviada sem preenchimento enviado do formulário {codigo}.");
            bool levaAsOpcoes = codigo == enviado.FormulariosDasRespostas.FormularioDoDado(ConjuntoBasicoDaInscricao.Cpf);
            FormularioDaInscricao parte = editado.ParteDoFormulario(codigo, levaAsOpcoes);
            if (_correcoes.TryGetValue(preenchimentoId, out CorrecaoPendente? correcao)) Atualizar(codigo, correcao, parte);
            else CriarSeDiferenteDoEnviado(codigo, preenchimentoId, parte, enviado);
        }
    }

    private void CriarSeDiferenteDoEnviado(string codigo, Guid preenchimentoId, FormularioDaInscricao parte, FormularioDaInscricao enviado)
    {
        if (new ComparacaoDoConteudoDaInscricao(parte.DefinicoesDasRespostas)
            .MesmoConteudo(parte.Preenchimento, ParteEnviada(codigo, enviado).Preenchimento)) return;
        Criar(preenchimentoId, parte);
        _formulariosComConteudoAlterado.Add(codigo);
    }

    private static FormularioDaInscricao ParteEnviada(string codigo, FormularioDaInscricao formulario) =>
        formulario.ParteDoFormulario(codigo, codigo == formulario.FormulariosDasRespostas.FormularioDoDado(ConjuntoBasicoDaInscricao.Cpf));

    private void Atualizar(string codigo, CorrecaoPendente correcao, FormularioDaInscricao parte)
    {
        if (correcao.Formulario.Equals(parte)) return;
        if (correcao.Formulario.VersaoFormularioId != parte.VersaoFormularioId ||
            !new ComparacaoDoConteudoDaInscricao(parte.DefinicoesDasRespostas).MesmoConteudo(correcao.Formulario.Preenchimento, parte.Preenchimento)) _formulariosComConteudoAlterado.Add(codigo);
        correcao.TrocarFormulario(parte);
        if (!_novas.Contains(correcao)) _alteradas.Add(correcao);
    }

    private CorrecaoPendente Criar(Guid preenchimentoId, FormularioDaInscricao parte)
    {
        CorrecaoPendente correcao = CorrecaoPendente.Criar(_inscricaoId, preenchimentoId, parte);
        _correcoes.Add(preenchimentoId, correcao);
        _novas.Add(correcao);
        return correcao;
    }
}
