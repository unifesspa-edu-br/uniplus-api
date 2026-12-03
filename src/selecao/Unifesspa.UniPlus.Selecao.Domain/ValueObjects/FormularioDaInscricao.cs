namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using System.Collections.ObjectModel;
using System.Text.Json;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Services;

public sealed class FormularioDaInscricao : IEquatable<FormularioDaInscricao>
{
    private FormularioDaInscricao(Guid versaoFormularioId, PreenchimentoDoCandidato preenchimento,
        IReadOnlyDictionary<string, JsonElement> derivados, IReadOnlyDictionary<string, DefinicaoDaResposta> definicoes, FormulariosDasRespostas formularios, IReadOnlyDictionary<string, DateOnly>? datas = null)
    {
        VersaoFormularioId = versaoFormularioId;
        Preenchimento = preenchimento;
        Derivados = derivados;
        DatasDeReferenciaDosDerivados = new ReadOnlyDictionary<string, DateOnly>(new Dictionary<string, DateOnly>(datas ?? new Dictionary<string, DateOnly>(), StringComparer.Ordinal));
        DefinicoesDasRespostas = definicoes;
        FormulariosDasRespostas = formularios;
    }

    public DateOnly? ReferenciaDaFaixaEtaria => DatasDeReferenciaDosDerivados.TryGetValue("FAIXA_ETARIA", out DateOnly data) ? data : null;
    public Guid VersaoFormularioId { get; }
    public PreenchimentoDoCandidato Preenchimento { get; }
    public IReadOnlyDictionary<string, JsonElement> Derivados { get; }
    public IReadOnlyDictionary<string, DateOnly> DatasDeReferenciaDosDerivados { get; }
    public IReadOnlyDictionary<string, DefinicaoDaResposta> DefinicoesDasRespostas { get; }

    public FormulariosDasRespostas FormulariosDasRespostas { get; }

    public bool Equals(FormularioDaInscricao? outro) => outro is not null && VersaoFormularioId == outro.VersaoFormularioId
        && ReferenciaDaFaixaEtaria == outro.ReferenciaDaFaixaEtaria && Preenchimento.Equals(outro.Preenchimento) && Derivados.Count == outro.Derivados.Count
        && Derivados.All(d => outro.Derivados.TryGetValue(d.Key, out JsonElement valor) && JsonElement.DeepEquals(d.Value, valor))
        && MesmasDatas(outro)
        && FormulariosDasRespostas.Equals(outro.FormulariosDasRespostas)
        && MesmasDefinicoes(outro);

    private bool MesmasDefinicoes(FormularioDaInscricao outro) => DefinicoesDasRespostas.Count == outro.DefinicoesDasRespostas.Count
        && DefinicoesDasRespostas.All(d => outro.DefinicoesDasRespostas.TryGetValue(d.Key, out DefinicaoDaResposta? valor) && d.Value == valor);

    private bool MesmasDatas(FormularioDaInscricao outro) =>
        DatasDeReferenciaDosDerivados.Count == outro.DatasDeReferenciaDosDerivados.Count
        && DatasDeReferenciaDosDerivados.All(d => outro.DatasDeReferenciaDosDerivados.TryGetValue(d.Key, out DateOnly data) && d.Value == data);

    public override bool Equals(object? obj) => obj is FormularioDaInscricao outro && Equals(outro);
    public override int GetHashCode() => HashCode.Combine(VersaoFormularioId, Preenchimento, Derivados.Count, DefinicoesDasRespostas.Count, FormulariosDasRespostas);

    /// <summary>
    /// O CPF é número de documento: a resposta dele é sempre gravada cifrada como identificador, qualquer que seja a
    /// classificação congelada no processo — reclassificar o dado não pode deixar o CPF em claro na inscrição nem no comprovante.
    /// </summary>
    private static readonly DefinicaoDaResposta DefinicaoDoCpf =
        DefinicaoDaResposta.De(TipoDeCampo.Texto, DefinicaoDaResposta.ClassificacaoIdentificador, dadoCodigo: ConjuntoBasicoDaInscricao.Cpf);

    /// <summary>Força a cifra do CPF e, quando admitida, da CIN.</summary>
    private static Dictionary<string, DefinicaoDaResposta> ComIdentificadoresCifrados(IEnumerable<KeyValuePair<string, DefinicaoDaResposta>> definicoes)
    {
        Dictionary<string, DefinicaoDaResposta> resultado = new(definicoes, StringComparer.Ordinal) { [ConjuntoBasicoDaInscricao.Cpf] = DefinicaoDoCpf };
        if (resultado.ContainsKey(ConjuntoBasicoDaInscricao.CinNumero))
        {
            resultado[ConjuntoBasicoDaInscricao.CinNumero] = DefinicaoDaResposta.De(TipoDeCampo.Texto,
                DefinicaoDaResposta.ClassificacaoIdentificador, dadoCodigo: ConjuntoBasicoDaInscricao.CinNumero);
        }
        return resultado;
    }

    public static FormularioDaInscricao Inicial(Guid versao, Cpf cpf) => new(versao,
        PreenchimentoDoCandidato.Criar(OpcoesDeCursoDaInscricao.Reidratar(null, null),
            new Dictionary<string, JsonElement>(StringComparer.Ordinal) { [ConjuntoBasicoDaInscricao.Cpf] = JsonSerializer.SerializeToElement((cpf ?? throw new ArgumentNullException(nameof(cpf))).Valor) },
            new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>(StringComparer.Ordinal), []),
        CopiarDerivados(new Dictionary<string, JsonElement>(StringComparer.Ordinal)), CopiarDefinicoes(ComIdentificadoresCifrados([])), FormulariosDasRespostas.Vazio);

    public static FormularioDaInscricao Reidratar(Guid versao, PreenchimentoDoCandidato preenchimento,
        IReadOnlyDictionary<string, JsonElement> derivados, IReadOnlyDictionary<string, DefinicaoDaResposta> definicoes, FormulariosDasRespostas formularios, IReadOnlyDictionary<string, DateOnly>? datas = null) =>
        new(versao, preenchimento, CopiarDerivados(derivados), CopiarDefinicoes(definicoes), formularios, datas);

    private static ReadOnlyDictionary<string, JsonElement> CopiarDerivados(IReadOnlyDictionary<string, JsonElement> derivados) =>
        new ReadOnlyDictionary<string, JsonElement>(derivados.ToDictionary(static d => d.Key, static d => d.Value.Clone(), StringComparer.Ordinal));

    private static ReadOnlyDictionary<string, DefinicaoDaResposta> CopiarDefinicoes(IReadOnlyDictionary<string, DefinicaoDaResposta> definicoes) =>
        new ReadOnlyDictionary<string, DefinicaoDaResposta>(new Dictionary<string, DefinicaoDaResposta>(definicoes, StringComparer.Ordinal));

    public Result<FormularioDaInscricao> Salvar(PreenchimentoDoCandidato recebido, RespostasAdmitidas admitidas, TitularDaInscricao titular)
    {
        ArgumentNullException.ThrowIfNull(recebido);
        ArgumentNullException.ThrowIfNull(admitidas);
        ArgumentNullException.ThrowIfNull(titular);
        List<FieldError> recusas = RecusasAoSalvar(recebido, admitidas, titular);
        return recusas.Count > 0 ? Result<FormularioDaInscricao>.ValidationFailure(recusas)
            : Result<FormularioDaInscricao>.Success(AplicarSalvamento(recebido.DescartarValoresOcultosForaDoTipo(admitidas), admitidas));
    }

    private static List<FieldError> RecusasAoSalvar(PreenchimentoDoCandidato recebido, RespostasAdmitidas admitidas, TitularDaInscricao titular) =>
    [
        .. recebido.RecusasDeForma(admitidas),
        .. titular.RecusasDoCpf(recebido.Respostas),
        .. ConferenciaDosNomesDoTitular.RecusasDoNome(recebido.Respostas, admitidas),
        .. ConferenciaDosNomesDoTitular.RecusasDoNomeSocialAoSalvar(recebido.Respostas, admitidas),
        .. recebido.RecusasDoEndereco(admitidas),
        .. recebido.Opcoes.RecusasAoSalvar(admitidas),
        .. recebido.RecusasDosAceites(admitidas.Termos),
    ];

    private FormularioDaInscricao AplicarSalvamento(PreenchimentoDoCandidato recebido, RespostasAdmitidas admitidas)
    {
        FormularioDaInscricao formulario = ComOpcoes(recebido.Opcoes);
        formulario = formulario.SalvoComRespostas(recebido.Respostas, admitidas);
        formulario = formulario.SalvoComGrupos(recebido.Grupos, admitidas);
        formulario = formulario.ComAceites(recebido.Aceites);
        return formulario.ComDefinicoes(admitidas.Definicoes).ComFormulariosDasRespostas(admitidas.Formularios);
    }

    internal FormularioDaInscricao EnviadoComDerivados(IReadOnlyDictionary<string, JsonElement> derivados,
        IReadOnlyDictionary<string, DefinicaoDaResposta> definicoes, MunicipiosConferidos conferidos, DateOnly? referencia) =>
        new(VersaoFormularioId, Preenchimento, CopiarDerivados(conferidos.DerivadosComNomes(derivados, definicoes)), DefinicoesDasRespostas,
            FormulariosDasRespostas, DatasComFaixaEtaria(derivados, referencia));

    private Dictionary<string, DateOnly> DatasComFaixaEtaria(IReadOnlyDictionary<string, JsonElement> derivados, DateOnly? referencia)
    {
        Dictionary<string, DateOnly> datas = new(DatasDeReferenciaDosDerivados, StringComparer.Ordinal);
        if (derivados.ContainsKey("FAIXA_ETARIA") && referencia is { } data) datas["FAIXA_ETARIA"] = data;
        else datas.Remove("FAIXA_ETARIA");
        return datas;
    }

    internal FormularioDaInscricao EnviadoComRespostas(IReadOnlyDictionary<string, JsonElement> respostas,
        RespostasAdmitidas admitidas, ResultadoDaAvaliacaoDaInscricao avaliacao, MunicipiosConferidos conferidos)
    {
        PreenchimentoDoCandidato aplicaveis = Preenchimento.CanonizarRespostas(respostas, admitidas.Definicoes).FiltrarRespostas(avaliacao.Formulario.Dados);
        Dictionary<string, JsonElement> semDerivados = aplicaveis.Respostas.Where(r => !Derivados.ContainsKey(r.Key))
            .ToDictionary(static r => r.Key, static r => r.Value, StringComparer.Ordinal);
        return ComPreenchimento(Preenchimento.ComRespostas(conferidos.RespostasComNomes(semDerivados, admitidas.Definicoes)));
    }

    internal FormularioDaInscricao EnviadoComGrupos(IReadOnlyDictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> grupos,
        RespostasAdmitidas admitidas, ResultadoDaAvaliacaoDaInscricao avaliacao, MunicipiosConferidos conferidos)
    {
        PreenchimentoDoCandidato aplicaveis = Preenchimento.CanonizarGrupos(grupos, admitidas.Definicoes).FiltrarGrupos(avaliacao.Formulario.Grupos);
        var calculadas = avaliacao.Formulario.Grupos.SelectMany(g => g.Ocorrencias.Select(o => (Chave: (g.Codigo, o.Id), o.Calculadas)))
            .ToDictionary(static o => o.Chave, static o => o.Calculadas);
        return ComPreenchimento(Preenchimento.ComGrupos(aplicaveis.Grupos.ToDictionary(static g => g.Key,
            g => (IReadOnlyList<OcorrenciaDeGrupoInscricao>)[.. g.Value.Select(o => o with
            {
                Calculadas = calculadas.GetValueOrDefault((g.Key, o.Id)) ?? o.Calculadas,
                Respostas = conferidos.SubitensComNomes(o.Respostas, admitidas.Definicoes),
            })], StringComparer.Ordinal)));
    }

    internal FormularioDaInscricao ParteDoFormulario(string formularioCodigo, bool levaAsOpcoes)
    {
        PreenchimentoDoCandidato preenchimento = PreenchimentoDoCandidato.Criar(
            levaAsOpcoes ? Preenchimento.Opcoes : OpcoesDeCursoDaInscricao.Reidratar(null, null),
            Selecionar(Preenchimento.Respostas, codigo => FormulariosDasRespostas.FormularioDoDado(codigo) == formularioCodigo),
            Selecionar(Preenchimento.Grupos, codigo => FormulariosDasRespostas.FormularioDoGrupo(codigo) == formularioCodigo),
            [.. Preenchimento.Aceites.Where(a => a.FormularioCodigo == formularioCodigo)]);
        return Reidratar(VersaoFormularioId, preenchimento, new Dictionary<string, JsonElement>(), DefinicoesDasRespostas, FormulariosDasRespostas, DatasDeReferenciaDosDerivados);
    }

    internal FormularioDaInscricao ComParte(FormularioDaInscricao parte, string formularioCodigo)
    {
        ArgumentNullException.ThrowIfNull(parte);
        PreenchimentoDoCandidato preenchimento = PreenchimentoDoCandidato.Criar(
            FormulariosDasRespostas.FormularioDoDado(ConjuntoBasicoDaInscricao.Cpf) == formularioCodigo ? parte.Preenchimento.Opcoes : Preenchimento.Opcoes,
            Substituir(Preenchimento.Respostas, parte.Preenchimento.Respostas, codigo => FormulariosDasRespostas.FormularioDoDado(codigo) == formularioCodigo,
                codigo => parte.FormulariosDasRespostas.FormularioDoDado(codigo) == formularioCodigo),
            Substituir(Preenchimento.Grupos, parte.Preenchimento.Grupos, codigo => FormulariosDasRespostas.FormularioDoGrupo(codigo) == formularioCodigo,
                codigo => parte.FormulariosDasRespostas.FormularioDoGrupo(codigo) == formularioCodigo),
            AceitesComParte(parte.Preenchimento.Aceites, formularioCodigo));
        return new(VersaoFormularioId, preenchimento, Derivados, DefinicoesComParte(parte, formularioCodigo),
            FormulariosDasRespostas.Unir(parte.FormulariosDasRespostas, formularioCodigo), DatasDeReferenciaDosDerivados);
    }

    private ReadOnlyDictionary<string, DefinicaoDaResposta> DefinicoesComParte(FormularioDaInscricao parte, string formularioCodigo)
    {
        HashSet<string> codigos = parte.FormulariosDasRespostas.Dados.Where(p => p.Value == formularioCodigo)
            .Select(static p => p.Key).ToHashSet(StringComparer.Ordinal);
        foreach ((string grupo, IReadOnlyList<OcorrenciaDeGrupoInscricao> ocorrencias) in parte.Preenchimento.Grupos)
            if (parte.FormulariosDasRespostas.FormularioDoGrupo(grupo) == formularioCodigo)
                foreach (OcorrenciaDeGrupoInscricao ocorrencia in ocorrencias) codigos.UnionWith(ocorrencia.Respostas.Keys.Where(c => parte.FormulariosDasRespostas.FormularioDoDado(c) is null));
        codigos.UnionWith(parte.FormulariosDasRespostas.Grupos.Where(p => p.Value == formularioCodigo).Select(static p => p.Key));
        Dictionary<string, DefinicaoDaResposta> definicoes = new(DefinicoesDasRespostas, StringComparer.Ordinal);
        foreach ((string codigo, DefinicaoDaResposta definicao) in parte.DefinicoesDasRespostas.Where(d => codigos.Contains(d.Key)))
            definicoes[codigo] = definicao;
        return CopiarDefinicoes(definicoes);
    }

    private List<AceiteDeTermo> AceitesComParte(IReadOnlyList<AceiteDeTermo> aceites, string formularioCodigo)
    {
        using IEnumerator<AceiteDeTermo> substitutos = aceites.Where(a => a.FormularioCodigo == formularioCodigo).GetEnumerator();
        List<AceiteDeTermo> resultado = [];
        foreach (AceiteDeTermo aceite in Preenchimento.Aceites)
        {
            if (aceite.FormularioCodigo != formularioCodigo) resultado.Add(aceite);
            else if (substitutos.MoveNext()) resultado.Add(substitutos.Current);
        }
        while (substitutos.MoveNext()) resultado.Add(substitutos.Current);
        return resultado;
    }

    private static Dictionary<string, T> Selecionar<T>(IReadOnlyDictionary<string, T> itens, Func<string, bool> pertence) =>
        itens.Where(item => pertence(item.Key)).ToDictionary(static item => item.Key, static item => item.Value, StringComparer.Ordinal);

    private static Dictionary<string, T> Substituir<T>(IReadOnlyDictionary<string, T> atuais, IReadOnlyDictionary<string, T> parte,
        Func<string, bool> pertenceAoAtual, Func<string, bool> pertenceAParte)
    {
        Dictionary<string, T> resultado = Selecionar(atuais, codigo => !pertenceAoAtual(codigo));
        foreach ((string codigo, T valor) in Selecionar(parte, pertenceAParte)) resultado[codigo] = valor;
        return resultado;
    }

    internal FormularioDaInscricao NaVersao(Guid versao) => new(versao, Preenchimento, Derivados, DefinicoesDasRespostas, FormulariosDasRespostas, DatasDeReferenciaDosDerivados);
    internal FormularioDaInscricao ComPrimeiraAdmitida(RespostasAdmitidas admitidas)
    {
        Guid? primeira = Preenchimento.Opcoes.Primeira is { } escolhida && admitidas.OfertasDeCurso.Contains(escolhida) ? escolhida : null;
        return ComOpcoes(OpcoesDeCursoDaInscricao.Reidratar(primeira, Preenchimento.Opcoes.Segunda));
    }

    internal FormularioDaInscricao ComSegundaAdmitida(RespostasAdmitidas admitidas)
    {
        Guid? primeira = Preenchimento.Opcoes.Primeira;
        Guid? segunda = Preenchimento.Opcoes.Segunda;
        return ComOpcoes(OpcoesDeCursoDaInscricao.Reidratar(primeira,
            OpcoesDeCursoDaInscricao.SegundaAdmissivel(primeira, segunda, admitidas) ? segunda : null));
    }

    internal FormularioDaInscricao ComOpcoes(OpcoesDeCursoDaInscricao opcoes) => ComPreenchimento(Preenchimento.ComOpcoes(opcoes));
    internal FormularioDaInscricao ComRespostasAdmitidas(RespostasAdmitidas admitidas) => ComPreenchimento(Preenchimento.ComRespostasAdmitidas(admitidas));
    internal FormularioDaInscricao ComGruposAdmitidos(RespostasAdmitidas admitidas) => ComPreenchimento(Preenchimento.ComGruposAdmitidos(admitidas));
    internal FormularioDaInscricao ComAceitesAdmitidos(RespostasAdmitidas admitidas) => ComPreenchimento(Preenchimento.ComAceitesAdmitidos(admitidas));
    internal FormularioDaInscricao SalvoComRespostas(IReadOnlyDictionary<string, JsonElement> respostas, RespostasAdmitidas admitidas) =>
        ComPreenchimento(Preenchimento.CanonizarRespostas(respostas, admitidas.Definicoes));
    internal FormularioDaInscricao SalvoComGrupos(IReadOnlyDictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> grupos, RespostasAdmitidas admitidas) =>
        ComPreenchimento(Preenchimento.CanonizarGrupos(grupos, admitidas.Definicoes));
    internal FormularioDaInscricao ComAceites(IReadOnlyList<AceiteDeTermo> aceites) => ComPreenchimento(Preenchimento.ComAceites(aceites));
    internal FormularioDaInscricao ComPreenchimento(PreenchimentoDoCandidato preenchimento) => new(VersaoFormularioId, preenchimento, Derivados, DefinicoesDasRespostas, FormulariosDasRespostas, DatasDeReferenciaDosDerivados);
    public FormularioDaInscricao SemDerivadosDe(IReadOnlySet<string> respostasAlteradas) => ComDerivados(
        Derivados.Where(d => !DerivadosDoSistema.Dependencias.TryGetValue(d.Key, out IReadOnlyList<string>? dependencias)
            || !dependencias.Any(respostasAlteradas.Contains)).ToDictionary(static d => d.Key, static d => d.Value, StringComparer.Ordinal));

    internal FormularioDaInscricao ComDatasDeReferencia(IReadOnlyDictionary<string, DateOnly> datas) =>
        new(VersaoFormularioId, Preenchimento, Derivados, DefinicoesDasRespostas, FormulariosDasRespostas,
            DatasDeReferenciaDosDerivados.Where(d => d.Key == "FAIXA_ETARIA").Concat(datas).ToDictionary(static d => d.Key, static d => d.Value, StringComparer.Ordinal));

    internal FormularioDaInscricao ComDerivados(IReadOnlyDictionary<string, JsonElement> derivados) => new(VersaoFormularioId, Preenchimento, CopiarDerivados(derivados), DefinicoesDasRespostas, FormulariosDasRespostas, DatasDeReferenciaDosDerivados);
    internal FormularioDaInscricao ComDefinicoes(IEnumerable<KeyValuePair<string, DefinicaoDaResposta>> definicoes) => new(VersaoFormularioId, Preenchimento, Derivados, CopiarDefinicoes(ComIdentificadoresCifrados(definicoes)), FormulariosDasRespostas, DatasDeReferenciaDosDerivados);

    internal FormularioDaInscricao ComFormulariosDasRespostas(FormulariosDasRespostas formularios) =>
        new(VersaoFormularioId, Preenchimento, Derivados, DefinicoesDasRespostas, formularios.ComRetiradosDe(FormulariosDasRespostas), DatasDeReferenciaDosDerivados);

    /// <summary>
    /// O comprovante nunca carrega número de documento — o domínio aplica
    /// esta invariante por si, independente do que a Infrastructure faça com o jsonb de respostas.
    /// </summary>
    public Dictionary<string, JsonElement> SemNumerosDeDocumento(IReadOnlyDictionary<string, JsonElement> respostas) =>
        respostas
            .Where(r => DefinicoesDasRespostas.TryGetValue(r.Key, out DefinicaoDaResposta? definicao) && !definicao.Identificador)
            .ToDictionary(static r => r.Key, static r => r.Value, StringComparer.Ordinal);

    /// <summary>
    /// As respostas sem as de cifra individual: o comprovante não as guarda em claro junto das demais,
    /// e as leva à parte, para o repositório cifrá-las.
    /// </summary>
    public Dictionary<string, JsonElement> SemCifraIndividual(IReadOnlyDictionary<string, JsonElement> respostas) =>
        respostas
            .Where(r => !TemCifraIndividual(r.Key))
            .ToDictionary(static r => r.Key, static r => r.Value, StringComparer.Ordinal);

    public Dictionary<string, JsonElement> ApenasCifraIndividual(IReadOnlyDictionary<string, JsonElement> respostas) =>
        respostas
            .Where(r => TemCifraIndividual(r.Key))
            .ToDictionary(static r => r.Key, static r => r.Value, StringComparer.Ordinal);

    private bool TemCifraIndividual(string dadoCodigo) =>
        DefinicoesDasRespostas.TryGetValue(dadoCodigo, out DefinicaoDaResposta? definicao) && definicao.CifraIndividual;

    /// <summary>
    /// A mesma exclusão de <see cref="SemNumerosDeDocumento"/>, aplicada às respostas de cada
    /// ocorrência dentro de cada grupo — um grupo repetível também pode coletar um dado
    /// <c>Identificador</c> por membro (ex.: documento de um dependente).
    /// </summary>
    public Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> SemNumerosDeDocumentoNosGrupos(
        IReadOnlyDictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> grupos) =>
        grupos.ToDictionary(
            static g => g.Key,
            g => (IReadOnlyList<OcorrenciaDeGrupoInscricao>)
                [.. g.Value.Select(o => new OcorrenciaDeGrupoInscricao(o.Id, SemCifraIndividual(SemNumerosDeDocumento(o.Respostas))))],
            StringComparer.Ordinal);
}
