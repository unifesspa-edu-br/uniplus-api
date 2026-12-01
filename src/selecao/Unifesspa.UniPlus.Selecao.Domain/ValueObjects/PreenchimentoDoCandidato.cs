namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using System.Collections.ObjectModel;
using System.Text.Json;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

public sealed class PreenchimentoDoCandidato : IEquatable<PreenchimentoDoCandidato>
{
    private PreenchimentoDoCandidato(OpcoesDeCursoDaInscricao opcoes, IReadOnlyDictionary<string, JsonElement> respostas,
        IReadOnlyDictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> grupos, IReadOnlyList<AceiteDeTermo> aceites, bool copiar = true, AvaliacaoFormulario? avaliacao = null)
    {
        _avaliacao = avaliacao;
        Opcoes = opcoes;
        Respostas = copiar ? CopiarRespostas(respostas) : respostas;
        Grupos = copiar ? CopiarGrupos(grupos) : grupos;
        Aceites = copiar ? Array.AsReadOnly(aceites.ToArray()) : aceites;
    }

    private readonly AvaliacaoFormulario? _avaliacao;

    public PreenchimentoDoCandidato ComAvaliacao(AvaliacaoFormulario avaliacao) =>
        new(Opcoes, Respostas, Grupos, Aceites, copiar: false, avaliacao: avaliacao ?? throw new ArgumentNullException(nameof(avaliacao)));

    public OpcoesDeCursoDaInscricao Opcoes { get; }
    public IReadOnlyDictionary<string, JsonElement> Respostas { get; }
    public IReadOnlyDictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> Grupos { get; }
    public IReadOnlyList<AceiteDeTermo> Aceites { get; }

    public static PreenchimentoDoCandidato Criar(OpcoesDeCursoDaInscricao opcoes, IReadOnlyDictionary<string, JsonElement> respostas,
        IReadOnlyDictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> grupos, IReadOnlyList<AceiteDeTermo> aceites)
    {
        ArgumentNullException.ThrowIfNull(opcoes);
        ArgumentNullException.ThrowIfNull(respostas);
        ArgumentNullException.ThrowIfNull(grupos);
        ArgumentNullException.ThrowIfNull(aceites);
        return new(opcoes, respostas, grupos, aceites);
    }

    /// <summary>Recebe o corpo sem copiá-lo antes da conferência de forma; valores recusados podem nem admitir cópia.</summary>
    public static PreenchimentoDoCandidato ParaValidacao(OpcoesDeCursoDaInscricao opcoes, IReadOnlyDictionary<string, JsonElement> respostas,
        IReadOnlyDictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> grupos, IReadOnlyList<AceiteDeTermo> aceites) =>
        new(opcoes, respostas, grupos, aceites, copiar: false);
    private static ReadOnlyDictionary<string, JsonElement> CopiarRespostas(IReadOnlyDictionary<string, JsonElement> respostas) =>
        new ReadOnlyDictionary<string, JsonElement>(respostas.ToDictionary(static r => r.Key, static r => r.Value.Clone(), StringComparer.Ordinal));
    private static ReadOnlyDictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> CopiarGrupos(
        IReadOnlyDictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> grupos) =>
        new ReadOnlyDictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>(grupos.ToDictionary(
            static g => g.Key, static g => (IReadOnlyList<OcorrenciaDeGrupoInscricao>)CopiarOcorrencias(g.Value)!, StringComparer.Ordinal));
    private static ReadOnlyCollection<OcorrenciaDeGrupoInscricao>? CopiarOcorrencias(IReadOnlyList<OcorrenciaDeGrupoInscricao> ocorrencias) =>
        ocorrencias is null ? null : Array.AsReadOnly(ocorrencias.Select(static o =>
            o is null ? null! : new OcorrenciaDeGrupoInscricao(o.Id, o.Respostas is null ? null! : CopiarRespostas(o.Respostas))).ToArray());

    public PreenchimentoDoCandidato ComOpcoes(OpcoesDeCursoDaInscricao opcoes) => Criar(opcoes, Respostas, Grupos, Aceites);
    public PreenchimentoDoCandidato ComRespostas(IReadOnlyDictionary<string, JsonElement> respostas) => Criar(Opcoes, respostas, Grupos, Aceites);
    public PreenchimentoDoCandidato ComGrupos(IReadOnlyDictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> grupos) => Criar(Opcoes, Respostas, grupos, Aceites);
    public PreenchimentoDoCandidato ComAceites(IReadOnlyList<AceiteDeTermo> aceites) => Criar(Opcoes, Respostas, Grupos, aceites);
    public IReadOnlyDictionary<string, JsonElement> RespostasAposMesclar(IReadOnlyDictionary<string, JsonElement> recebidas) => MesclarRespostas(Respostas, recebidas ?? throw new ArgumentNullException(nameof(recebidas)));
    public IReadOnlyDictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> GruposAposMesclar(IReadOnlyDictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> recebidos)
    {
        ArgumentNullException.ThrowIfNull(recebidos);
        Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> resultado = new(Grupos, StringComparer.Ordinal);
        foreach ((string codigo, IReadOnlyList<OcorrenciaDeGrupoInscricao> ocorrencias) in recebidos) resultado[codigo] = ocorrencias;
        return resultado;
    }
    public PreenchimentoDoCandidato CanonizarRespostas(IReadOnlyDictionary<string, JsonElement> recebidas, IReadOnlyDictionary<string, DefinicaoDaResposta> definicoes) =>
        ComRespostas(Canonizar(MesclarRespostas(Respostas, recebidas ?? throw new ArgumentNullException(nameof(recebidas))), definicoes));
    public PreenchimentoDoCandidato CanonizarGrupos(IReadOnlyDictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> recebidos, IReadOnlyDictionary<string, DefinicaoDaResposta> definicoes) =>
        ComGrupos(TransformarGrupos(GruposAposMesclar(recebidos), r => Canonizar(MesclarRespostas(new Dictionary<string, JsonElement>(StringComparer.Ordinal), r), definicoes)));
    public PreenchimentoDoCandidato FiltrarRespostas(IReadOnlyDictionary<string, DadoResolvido> dados) => ComRespostas(RespostasAplicaveis(Respostas, dados));
    public PreenchimentoDoCandidato FiltrarGrupos(IReadOnlyList<AvaliacaoGrupo> grupos) => ComGrupos(GruposAplicaveis(grupos));
    public static Dictionary<string, JsonElement> Mesclar(IReadOnlyDictionary<string, JsonElement> atual, IReadOnlyDictionary<string, JsonElement> recebida) => MesclarRespostas(atual, recebida ?? throw new ArgumentNullException(nameof(recebida)));

    public PreenchimentoDoCandidato ComRespostasAdmitidas(RespostasAdmitidas admitidas) =>
        ComRespostas(Respostas.Where(r => admitidas.DoNivelSuperior.Contains(r.Key))
            .ToDictionary(static r => r.Key, static r => r.Value, StringComparer.Ordinal));

    public PreenchimentoDoCandidato ComGruposAdmitidos(RespostasAdmitidas admitidas) =>
        ComGrupos(Grupos.Where(g => admitidas.SubitensPorGrupo.ContainsKey(g.Key)).ToDictionary(
            static g => g.Key, g => (IReadOnlyList<OcorrenciaDeGrupoInscricao>)[.. g.Value.Select(o => o with
            {
                Respostas = o.Respostas.Where(r => admitidas.SubitensPorGrupo[g.Key].Contains(r.Key))
                    .ToDictionary(static r => r.Key, static r => r.Value, StringComparer.Ordinal),
            })], StringComparer.Ordinal));

    public PreenchimentoDoCandidato ComAceitesAdmitidos(RespostasAdmitidas admitidas) =>
        ComAceites([.. Aceites.Where(a => admitidas.Termos.TryGetValue(new TermoNoFormulario(a.FormularioCodigo, a.Codigo), out TermoAdmitido? termo)
            && a.ValeParaAVersao(termo))]);

    public bool Equals(PreenchimentoDoCandidato? outro) => outro is not null && Opcoes == outro.Opcoes
        && RespostasIguais(Respostas, outro.Respostas) && GruposIguais(outro.Grupos) && Aceites.SequenceEqual(outro.Aceites);

    public override bool Equals(object? obj) => obj is PreenchimentoDoCandidato outro && Equals(outro);

    public override int GetHashCode() => HashCode.Combine(Opcoes, Respostas.Count, Grupos.Count, Aceites.Count);
    private static bool RespostasIguais(IReadOnlyDictionary<string, JsonElement>? primeira, IReadOnlyDictionary<string, JsonElement>? segunda) =>
        ReferenceEquals(primeira, segunda) || (primeira is not null && segunda is not null && primeira.Count == segunda.Count && primeira.All(r => segunda.TryGetValue(r.Key, out JsonElement valor) && JsonElement.DeepEquals(r.Value, valor)));

    private bool GruposIguais(IReadOnlyDictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> outros) =>
        Grupos.Count == outros.Count && Grupos.All(g => outros.TryGetValue(g.Key, out IReadOnlyList<OcorrenciaDeGrupoInscricao>? ocorrencias)
            && OcorrenciasIguais(g.Value, ocorrencias));
    private static bool OcorrenciasIguais(IReadOnlyList<OcorrenciaDeGrupoInscricao>? primeira, IReadOnlyList<OcorrenciaDeGrupoInscricao>? segunda) =>
        ReferenceEquals(primeira, segunda) || (primeira is not null && segunda is not null && primeira.Count == segunda.Count
            && primeira.Zip(segunda).All(par => ReferenceEquals(par.First, par.Second) || (par.First is not null && par.Second is not null
                && par.First.Id == par.Second.Id && RespostasIguais(par.First.Respostas, par.Second.Respostas))));


    public PreenchimentoDoCandidato MescladoCom(PreenchimentoDoCandidato recebido)
    {
        ArgumentNullException.ThrowIfNull(recebido);
        Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> grupos = new(Grupos, StringComparer.Ordinal);
        foreach ((string codigo, IReadOnlyList<OcorrenciaDeGrupoInscricao> ocorrencias) in recebido.Grupos)
        {
            grupos[codigo] = ocorrencias;
        }
        return Criar(recebido.Opcoes, MesclarRespostas(Respostas, recebido.Respostas), grupos, recebido.Aceites);
    }
    private static Dictionary<string, JsonElement> MesclarRespostas(IReadOnlyDictionary<string, JsonElement> atual, IReadOnlyDictionary<string, JsonElement> recebida)
    {
        Dictionary<string, JsonElement> mesclado = new(atual, StringComparer.Ordinal);
        foreach ((string codigo, JsonElement valor) in recebida)
        {
            if (valor.ValueKind == JsonValueKind.Null) { mesclado.Remove(codigo); }
            else { mesclado[codigo] = valor; }
        }
        return mesclado;
    }

    public PreenchimentoDoCandidato NaFormaCanonica(IReadOnlyDictionary<string, DefinicaoDaResposta> definicoes) =>
        Criar(Opcoes, Canonizar(Respostas, definicoes), TransformarGrupos(Grupos, r => Canonizar(r, definicoes)), Aceites);

    private static Dictionary<string, JsonElement> Canonizar(IReadOnlyDictionary<string, JsonElement> respostas, IReadOnlyDictionary<string, DefinicaoDaResposta> definicoes) =>
        respostas.ToDictionary(static r => r.Key, r => definicoes.TryGetValue(r.Key, out DefinicaoDaResposta? definicao) ? definicao.NaFormaCanonica(r.Value) : r.Value, StringComparer.Ordinal);

    public PreenchimentoDoCandidato SemValoresNulos() =>
        Criar(Opcoes, MesclarRespostas(new Dictionary<string, JsonElement>(StringComparer.Ordinal), Respostas),
            TransformarGrupos(Grupos, static r => MesclarRespostas(new Dictionary<string, JsonElement>(StringComparer.Ordinal), r)), Aceites);

    private static Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> TransformarGrupos(
        IReadOnlyDictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> grupos, Func<IReadOnlyDictionary<string, JsonElement>, IReadOnlyDictionary<string, JsonElement>> transformar) =>
        grupos.ToDictionary(static g => g.Key, g => (IReadOnlyList<OcorrenciaDeGrupoInscricao>)[.. g.Value.Select(o => o with { Respostas = transformar(o.Respostas) })], StringComparer.Ordinal);

    public PreenchimentoDoCandidato QueSeAplicam(IReadOnlyDictionary<string, DadoResolvido> dados, IReadOnlyList<AvaliacaoGrupo> grupos) =>
        Criar(Opcoes, RespostasAplicaveis(Respostas, dados), GruposAplicaveis(grupos), Aceites);

    private static Dictionary<string, JsonElement> RespostasAplicaveis(IReadOnlyDictionary<string, JsonElement> respostas, IReadOnlyDictionary<string, DadoResolvido> dados) =>
        respostas.Where(r => !(dados.TryGetValue(r.Key, out DadoResolvido? dado) && dado.Estado == EstadoDado.NaoAplicavel))
            .ToDictionary(static r => r.Key, static r => r.Value, StringComparer.Ordinal);

    private Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> GruposAplicaveis(IReadOnlyList<AvaliacaoGrupo> grupos)
    {
        Dictionary<string, AvaliacaoGrupo> avaliados = grupos.ToDictionary(static g => g.Codigo, StringComparer.Ordinal);
        return Grupos.Where(g => !avaliados.TryGetValue(g.Key, out AvaliacaoGrupo? a) || a.Estado != EstadoDado.NaoAplicavel)
            .ToDictionary(static g => g.Key, g => avaliados.TryGetValue(g.Key, out AvaliacaoGrupo? a) ? OcorrenciasAplicaveis(g.Value, a) : g.Value, StringComparer.Ordinal);
    }

    private static IReadOnlyList<OcorrenciaDeGrupoInscricao> OcorrenciasAplicaveis(IReadOnlyList<OcorrenciaDeGrupoInscricao> ocorrencias, AvaliacaoGrupo grupo)
    {
        Dictionary<string, AvaliacaoOcorrencia> avaliadas = grupo.Ocorrencias.ToDictionary(static o => o.Id, StringComparer.Ordinal);
        return [.. ocorrencias.Select(o => avaliadas.TryGetValue(o.Id, out AvaliacaoOcorrencia? a) ? o with { Respostas = RespostasAplicaveis(o.Respostas, a.Dados) } : o)];
    }

    public IReadOnlyList<FieldError> RecusasDeForma(RespostasAdmitidas admitidas)
        => _avaliacao is null ? RecusasDeForma(Respostas, Grupos, admitidas)
            : SemRecusasDeValoresOcultos(RecusasDeForma(Respostas, Grupos, admitidas), _avaliacao);

    public static IReadOnlyList<FieldError> RecusasDeForma(IReadOnlyDictionary<string, JsonElement> respostas,
        IReadOnlyDictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> grupos, RespostasAdmitidas admitidas, bool envio = false)
    {
        ArgumentNullException.ThrowIfNull(respostas);
        ArgumentNullException.ThrowIfNull(grupos);
        ArgumentNullException.ThrowIfNull(admitidas);
        bool SoDeGrupo(string dado) => admitidas.Definicoes.ContainsKey(dado) && !admitidas.DoNivelSuperior.Contains(dado);
        List<FieldError> recusas = [.. respostas.Keys.Where(SoDeGrupo).Select(dado => new FieldError(dado, new DomainError(
            InscricaoErrorCodes.DadoSoDeGrupo, "Este campo só pode ser respondido dentro de uma ocorrência do grupo. Remova-o das respostas de nível superior e informe-o na ocorrência.")))];
        recusas.AddRange(ConferirValores(respostas.Where(r => !SoDeGrupo(r.Key)).ToDictionary(static r => r.Key, static r => r.Value, StringComparer.Ordinal), grupos, admitidas.Definicoes, admitidas.SubitensPorGrupo, envio));
        return recusas;
    }

    public static List<FieldError> ConferirValores(IReadOnlyDictionary<string, JsonElement> respostas,
        IReadOnlyDictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> grupos, IReadOnlyDictionary<string, DefinicaoDaResposta> definicoes,
        IReadOnlyDictionary<string, IReadOnlySet<string>> subitensPorGrupo, bool envio = false)
    {
        ArgumentNullException.ThrowIfNull(respostas);
        ArgumentNullException.ThrowIfNull(grupos);
        ArgumentNullException.ThrowIfNull(definicoes);
        ArgumentNullException.ThrowIfNull(subitensPorGrupo);
        List<FieldError> recusas = [.. RecusasDeValor(respostas, definicoes, string.Empty, envio)];
        foreach ((string codigo, IReadOnlyList<OcorrenciaDeGrupoInscricao> ocorrencias) in grupos)
        {
            recusas.AddRange(RecusasDoGrupo(codigo, ocorrencias, definicoes, subitensPorGrupo, envio));
        }
        return recusas;
    }

    private static IEnumerable<FieldError> RecusasDoGrupo(string codigo, IReadOnlyList<OcorrenciaDeGrupoInscricao> ocorrencias,
        IReadOnlyDictionary<string, DefinicaoDaResposta> definicoes, IReadOnlyDictionary<string, IReadOnlySet<string>> subitensPorGrupo, bool envio)
    {
        if (!subitensPorGrupo.TryGetValue(codigo, out IReadOnlySet<string>? subitens))
        {
            return [new FieldError(codigo, new DomainError(InscricaoErrorCodes.GrupoForaDoFormulario,
                "Este grupo não pertence ao formulário desta inscrição. Remova-o das respostas."))];
        }
        HashSet<int> semIdentidade = [.. PosicoesSemIdentidade(ocorrencias)];
        return [.. ocorrencias.SelectMany((o, posicao) => semIdentidade.Contains(posicao)
            ? [RecusaDeIdentidade(codigo, o)]
            : RecusasDaOcorrencia(codigo, o, subitens, definicoes, envio))];
    }

    /// <summary>
    /// Só a identidade das ocorrências, dos grupos que o formulário tem: sem ela a avaliação do formulário não roda. Grupo fora do
    /// formulário não tem os ids conferidos.
    /// </summary>
    public static IReadOnlyList<FieldError> RecusasDaIdentidadeDasOcorrencias(
        IReadOnlyDictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> grupos, RespostasAdmitidas admitidas)
    {
        ArgumentNullException.ThrowIfNull(grupos);
        ArgumentNullException.ThrowIfNull(admitidas);
        return [.. grupos.Where(g => admitidas.SubitensPorGrupo.ContainsKey(g.Key))
            .SelectMany(g => PosicoesSemIdentidade(g.Value).Select(posicao => RecusaDeIdentidade(g.Key, g.Value[posicao])))];
    }

    /// <summary>Id em branco ou já usado por uma ocorrência anterior: a primeira com o id continua válida.</summary>
    private static List<int> PosicoesSemIdentidade(IReadOnlyList<OcorrenciaDeGrupoInscricao> ocorrencias)
    {
        HashSet<string> ids = new(StringComparer.Ordinal);
        List<int> posicoes = [];
        for (int posicao = 0; posicao < ocorrencias.Count; posicao++)
        {
            string id = ocorrencias[posicao].Id;
            if (string.IsNullOrWhiteSpace(id) || !ids.Add(id)) posicoes.Add(posicao);
        }
        return posicoes;
    }

    private static FieldError RecusaDeIdentidade(string grupo, OcorrenciaDeGrupoInscricao ocorrencia) =>
        new($"{grupo}.{ocorrencia.Id}", new DomainError(InscricaoErrorCodes.GrupoIdDuplicado,
            "Cada ocorrência do grupo precisa de um identificador próprio, não vazio e não repetido."));

    private static IEnumerable<FieldError> RecusasDaOcorrencia(string grupo, OcorrenciaDeGrupoInscricao ocorrencia,
        IReadOnlySet<string> subitens, IReadOnlyDictionary<string, DefinicaoDaResposta> definicoes, bool envio)
    {
        string prefixo = $"{grupo}.{ocorrencia.Id}.";
        return ocorrencia.Respostas.Keys.Where(dado => !subitens.Contains(dado)).Select(dado => new FieldError(prefixo + dado,
            new DomainError(InscricaoErrorCodes.DadoForaDoGrupo, "Este campo não pertence ao grupo. Remova-o desta ocorrência e responda-o fora do grupo, se o formulário o pedir.")))
            .Concat(RecusasDeValor(ocorrencia.Respostas.Where(r => subitens.Contains(r.Key)).ToDictionary(static r => r.Key, static r => r.Value, StringComparer.Ordinal), definicoes, prefixo, envio));
    }

    private static IEnumerable<FieldError> RecusasDeValor(IReadOnlyDictionary<string, JsonElement> respostas, IReadOnlyDictionary<string, DefinicaoDaResposta> definicoes, string prefixo, bool envio)
    {
        foreach ((string codigo, JsonElement valor) in respostas)
        {
            if (!definicoes.TryGetValue(codigo, out DefinicaoDaResposta? definicao))
                yield return new FieldError(prefixo + codigo, new DomainError(InscricaoErrorCodes.DadoForaDoFormulario, "Este campo não pertence ao formulário desta inscrição."));
            else if (valor.ValueKind != JsonValueKind.Null && !definicao.Aceita(valor))
                yield return new FieldError(prefixo + codigo, new DomainError(InscricaoErrorCodes.ValorForaDoTipo, "A resposta não tem o tipo que o campo pede."));
            else if (valor.ValueKind != JsonValueKind.Null)
                foreach (FieldError recusa in definicao.RecusasDasEscolhas(prefixo + codigo, valor, envio)) yield return recusa;
        }
    }

    /// <summary>Remove recusas de valor dos itens e grupos que a avaliação não declarou visíveis.</summary>
    public static List<FieldError> SemRecusasDeValoresOcultos(IEnumerable<FieldError> recusas, AvaliacaoFormulario avaliacao)
    {
        ArgumentNullException.ThrowIfNull(recusas);
        ArgumentNullException.ThrowIfNull(avaliacao);
        HashSet<string> ocultos = CamposOcultos(avaliacao);
        List<FieldError> aplicaveis = [.. recusas.Where(r => !EhRecusaDeValor(r) || r.Field is null || !ocultos.Any(c =>
            c.EndsWith('.') ? r.Field.StartsWith(c, StringComparison.Ordinal)
                : CampoPertenceAoItem(r.Field, c)))];
        return OrdenarRecusasDeValor(aplicaveis, avaliacao);
    }

    internal static bool CampoPertenceAoItem(string? campo, string codigo) =>
        campo == codigo || campo?.StartsWith(codigo + "[", StringComparison.Ordinal) == true
        || campo == codigo + "." + EnderecoDeclarado.ComponenteLogradouro
        || campo == codigo + "." + EnderecoDeclarado.ComponenteBairro;

    private static HashSet<string> CamposOcultos(AvaliacaoFormulario avaliacao)
    {
        HashSet<string> ocultos = [.. avaliacao.Itens.Where(static i => i.Visivel != Ternario.Verdadeiro).Select(static i => i.DadoCodigo)];
        foreach (AvaliacaoGrupo grupo in avaliacao.Grupos)
        {
            if (grupo.Visivel != Ternario.Verdadeiro) ocultos.Add(grupo.Codigo + ".");
            foreach (AvaliacaoOcorrencia ocorrencia in grupo.Ocorrencias)
                foreach (AvaliacaoItem item in ocorrencia.Itens.Where(static i => i.Visivel != Ternario.Verdadeiro))
                    ocultos.Add($"{grupo.Codigo}.{ocorrencia.Id}.{item.DadoCodigo}");
        }
        return ocultos;
    }

    private static List<FieldError> OrdenarRecusasDeValor(List<FieldError> recusas, AvaliacaoFormulario avaliacao)
    {
        List<string> campos = [];
        foreach (AvaliacaoPagina pagina in avaliacao.Paginas)
        {
            campos.AddRange(avaliacao.Itens.Where(i => i.PaginaCodigo == pagina.Codigo).Select(static i => i.DadoCodigo));
            foreach (AvaliacaoGrupo grupo in avaliacao.Grupos.Where(g => g.PaginaCodigo == pagina.Codigo))
                foreach (AvaliacaoOcorrencia ocorrencia in grupo.Ocorrencias)
                    campos.AddRange(ocorrencia.Itens.Select(i => $"{grupo.Codigo}.{ocorrencia.Id}.{i.DadoCodigo}"));
        }
        int Ordem(FieldError erro) => campos.FindIndex(c => CampoPertenceAoItem(erro.Field, c)) is int indice && indice >= 0 ? indice : int.MaxValue;
        Queue<FieldError> ordenadas = new(recusas.Where(EhRecusaDeValor).OrderBy(Ordem));
        return [.. recusas.Select(r => EhRecusaDeValor(r) ? ordenadas.Dequeue() : r)];
    }

    public static bool EhRecusaDeValor(FieldError recusa) => (recusa ?? throw new ArgumentNullException(nameof(recusa))).Error.Code is
        InscricaoErrorCodes.ValorForaDoTipo or InscricaoErrorCodes.OpcaoNaoPermitida or InscricaoErrorCodes.ValorRepetido or InscricaoErrorCodes.QuantidadeAcimaDoMaximo or InscricaoErrorCodes.QuantidadeAbaixoDoMinimo
        or InscricaoErrorCodes.EnderecoLogradouroObrigatorio or InscricaoErrorCodes.EnderecoBairroObrigatorio;

    public IEnumerable<FieldError> RecusasDoEndereco(RespostasAdmitidas admitidas, bool envio = false) =>
        EnderecosRecusados(admitidas ?? throw new ArgumentNullException(nameof(admitidas)), envio);

    private IEnumerable<FieldError> EnderecosRecusados(RespostasAdmitidas admitidas, bool envio) =>
        admitidas.Definicoes.Where(d => d.Value.Tipo == TipoDoValorDeResposta.Endereco && Respostas.ContainsKey(d.Key))
            .SelectMany(d => RecusasDoEnderecoDeclarado(d.Key, Respostas[d.Key], envio));

    private static IEnumerable<FieldError> RecusasDoEnderecoDeclarado(string codigo, JsonElement valor, bool envio)
    {
        if (!EnderecoDeclarado.TentarLer(valor, out EnderecoDeclarado endereco) || endereco.EmBranco) return [];
        return RecusasDoCep(codigo, endereco).Concat(RecusasDoComplemento(codigo, endereco))
            .Concat(envio ? RecusasDoEnderecoNoEnvio(codigo, endereco) : []);
    }

    private static IEnumerable<FieldError> RecusasDoEnderecoNoEnvio(string codigo, EnderecoDeclarado endereco)
    {
        if (string.IsNullOrWhiteSpace(endereco.Logradouro))
            yield return new FieldError(codigo + "." + EnderecoDeclarado.ComponenteLogradouro, new DomainError(InscricaoErrorCodes.EnderecoLogradouroObrigatorio,
                "Informe o logradouro (rua, avenida ou similar) do seu endereço."));
        if (string.IsNullOrWhiteSpace(endereco.Bairro))
            yield return new FieldError(codigo + "." + EnderecoDeclarado.ComponenteBairro, new DomainError(InscricaoErrorCodes.EnderecoBairroObrigatorio,
                "Informe o bairro do seu endereço."));
    }

    private static IEnumerable<FieldError> RecusasDoCep(string codigo, EnderecoDeclarado endereco) =>
        endereco.CepSomenteDigitos is null ? [new FieldError(codigo, new DomainError(InscricaoErrorCodes.EnderecoSemCep,
            "Informe o CEP do seu endereço, com 8 dígitos. Se você não sabe o CEP, consulte a busca dos Correios; se o seu bairro não tem CEP próprio, use o CEP geral da sua cidade e descreva o endereço real no complemento."))] : [];

    private static IEnumerable<FieldError> RecusasDoComplemento(string codigo, EnderecoDeclarado endereco) =>
        endereco.Complemento is { Length: > EnderecoDeclarado.ComplementoMaxLength } ? [new FieldError(codigo, new DomainError(InscricaoErrorCodes.EnderecoComplementoLongo,
            $"O complemento aceita até {EnderecoDeclarado.ComplementoMaxLength} caracteres. Resuma a descrição do seu endereço."))] : [];

    public IEnumerable<FieldError> RecusasDosAceites(IReadOnlyDictionary<TermoNoFormulario, TermoAdmitido> termos) =>
        ConferirAceites(termos ?? throw new ArgumentNullException(nameof(termos)));

    private IEnumerable<FieldError> ConferirAceites(IReadOnlyDictionary<TermoNoFormulario, TermoAdmitido> termos)
    {
        HashSet<TermoNoFormulario> vistos = [];
        for (int indice = 0; indice < Aceites.Count; indice++)
        {
            FieldError? recusa = RecusaDoAceite(Aceites[indice], indice, vistos, termos);
            if (recusa is not null) yield return recusa;
        }
    }

    private static FieldError? RecusaDoAceite(AceiteDeTermo aceite, int indice, HashSet<TermoNoFormulario> vistos, IReadOnlyDictionary<TermoNoFormulario, TermoAdmitido> termos)
    {
        string campo = $"aceites[{indice}]";
        TermoNoFormulario termoAceito = new(aceite.FormularioCodigo, aceite.Codigo);
        if (!vistos.Add(termoAceito)) return new FieldError(campo, new DomainError(InscricaoErrorCodes.AceiteRepetido,
            "O termo foi aceito mais de uma vez. Envie um único aceite para cada termo."));
        if (!termos.TryGetValue(termoAceito, out TermoAdmitido? termo)) return new FieldError(campo, new DomainError(InscricaoErrorCodes.AceiteForaDoFormulario,
            "O termo não faz parte do formulário. Recarregue a página e aceite os termos exibidos."));
        return aceite.ValeParaAVersao(termo) ? null : new FieldError(campo, new DomainError(InscricaoErrorCodes.AceiteDeOutraVersao,
            "O aceite do termo não é da versão que o formulário apresenta. Recarregue a página e aceite o termo exibido."));
    }

    public PreenchimentoDoCandidato DescartarValoresOcultosForaDoTipo(RespostasAdmitidas admitidas)
    {
        if (_avaliacao is null) return Criar(Opcoes, Respostas, Grupos, Aceites);
        HashSet<string> ocultos = CamposOcultos(_avaliacao);
        Dictionary<string, JsonElement> respostas = Descartar(Respostas, string.Empty, ocultos, admitidas);
        Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> grupos = Grupos.ToDictionary(
            static g => g.Key, g => (IReadOnlyList<OcorrenciaDeGrupoInscricao>)[.. g.Value.Select(o => o with
            {
                Respostas = Descartar(o.Respostas, $"{g.Key}.{o.Id}.", ocultos, admitidas),
            })], StringComparer.Ordinal);
        return Criar(Opcoes, respostas, grupos, Aceites);
    }

    private static Dictionary<string, JsonElement> Descartar(IReadOnlyDictionary<string, JsonElement> respostas,
        string prefixo, HashSet<string> ocultos, RespostasAdmitidas admitidas) =>
        respostas.ToDictionary(static r => r.Key, r => ValorParaSalvar(r.Key, r.Value, prefixo, ocultos, admitidas), StringComparer.Ordinal);

    private static JsonElement ValorParaSalvar(string codigo, JsonElement valor, string prefixo,
        HashSet<string> ocultos, RespostasAdmitidas admitidas)
    {
        string campo = prefixo + codigo;
        bool oculto = ocultos.Any(c => c.EndsWith('.') ? campo.StartsWith(c, StringComparison.Ordinal) : campo == c);
        return oculto && valor.ValueKind != JsonValueKind.Null && admitidas.Definicoes.TryGetValue(codigo, out DefinicaoDaResposta? definicao)
            && !definicao.Aceita(valor) ? JsonSerializer.SerializeToElement<object?>(null) : valor;
    }
}
