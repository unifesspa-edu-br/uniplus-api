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

    private static Dictionary<string, T> Selecionar<T>(IReadOnlyDictionary<string, T> itens, Func<string, bool> pertence) =>
        itens.Where(item => pertence(item.Key)).ToDictionary(static item => item.Key, static item => item.Value, StringComparer.Ordinal);

    internal FormularioDaInscricao NaVersao(Guid versao) => new(versao, Preenchimento, Derivados, DefinicoesDasRespostas, FormulariosDasRespostas, DatasDeReferenciaDosDerivados);
    internal FormularioDaInscricao ComOpcoesAdmitidas(RespostasAdmitidas admitidas) =>
        ComOpcoes(Preenchimento.Opcoes.AdmitidasNaVersao(admitidas));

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
        new(VersaoFormularioId, Preenchimento, Derivados, DefinicoesDasRespostas,
            formularios.ComRetiradosDe(FormulariosDasRespostas).ComOsCalculadosGravadosDe(FormulariosDasRespostas, Derivados.Keys), DatasDeReferenciaDosDerivados);

    /// <summary>
    /// Separa as respostas cifradas e omite CPF e número da CIN do comprovante. O número de documento de cada ocorrência de
    /// grupo vai à área cifrada, com o código que diz o grupo, a ocorrência e o dado.
    /// </summary>
    internal PreenchimentoDoCandidato PreenchimentoParaOComprovante()
    {
        Dictionary<string, JsonElement> respostas = Preenchimento.Respostas
            .Where(r => !EhCpfOuNumeroDaCin(r.Key))
            .ToDictionary(static r => r.Key, static r => r.Value, StringComparer.Ordinal);
        Dictionary<string, JsonElement> cifradas = new(
            RespostasPorCifra(respostas, true).Concat(NumerosDeDocumentoDasOcorrencias()), StringComparer.Ordinal);
        return PreenchimentoDoCandidato.Criar(Preenchimento.Opcoes, RespostasPorCifra(respostas, false),
            SemNumerosDeDocumentoNosGrupos(Preenchimento.Grupos), Preenchimento.Aceites)
            .ComRespostasSensiveis(cifradas);
    }

    private IEnumerable<KeyValuePair<string, JsonElement>> NumerosDeDocumentoDasOcorrencias() =>
        from grupo in Preenchimento.Grupos
        from ocorrencia in grupo.Value
        from resposta in NumerosDeDocumentoDe(ocorrencia)
        select KeyValuePair.Create(new CodigoDoDadoNaOcorrencia(grupo.Key, ocorrencia.Id, resposta.Key).Codigo, resposta.Value);

    // O CPF da própria pessoa aparece só no cartão: na ocorrência dela não se guarda o CPF nem o número da CIN, que é o mesmo.
    private IEnumerable<KeyValuePair<string, JsonElement>> NumerosDeDocumentoDe(OcorrenciaDeGrupoInscricao ocorrencia)
    {
        bool daPropriaPessoa = CandidatoComoMembro.EhDoCandidato(ocorrencia.Respostas);
        return ocorrencia.Respostas.Where(r => EhNumeroDeDocumento(r.Key) && !(daPropriaPessoa && EhCpfOuNumeroDaCin(r.Key)));
    }

    private bool EhNumeroDeDocumento(string codigo) =>
        DefinicoesDasRespostas.TryGetValue(codigo, out DefinicaoDaResposta? definicao) && (definicao.Identificador || EhCpf(codigo));

    private bool EhCpfOuNumeroDaCin(string codigo) => codigo == ConjuntoBasicoDaInscricao.CinNumero || EhCpf(codigo);

    private bool EhCpf(string codigo) =>
        ConjuntoBasicoDaInscricao.EhCpf(codigo, DefinicoesDasRespostas.TryGetValue(codigo, out DefinicaoDaResposta? definicao) ? definicao.Formato : null);

    /// <summary>Retira identificadores e códigos sem definição dos valores informados.</summary>
    public Dictionary<string, JsonElement> SemNumerosDeDocumento(IReadOnlyDictionary<string, JsonElement> respostas) =>
        ComDefinicaoQue(respostas, static definicao => !definicao.Identificador);

    private Dictionary<string, JsonElement> RespostasPorCifra(IReadOnlyDictionary<string, JsonElement> respostas, bool cifrada) =>
        ComDefinicaoQue(respostas, definicao => definicao.Cifrada == cifrada);

    /// <summary>As respostas cuja definição atende ao critério; o código sem definição é descartado.</summary>
    private Dictionary<string, JsonElement> ComDefinicaoQue(IReadOnlyDictionary<string, JsonElement> respostas, Func<DefinicaoDaResposta, bool> criterio) =>
        respostas.Where(r => DefinicoesDasRespostas.TryGetValue(r.Key, out DefinicaoDaResposta? definicao) && criterio(definicao))
            .ToDictionary(static r => r.Key, static r => r.Value, StringComparer.Ordinal);

    /// <summary>
    /// As respostas de cada ocorrência de grupo excluem identificadores, dados de cifra individual e o CPF reconhecido pelo
    /// formato, além dos códigos sem definição.
    /// </summary>
    public Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> SemNumerosDeDocumentoNosGrupos(
        IReadOnlyDictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> grupos) =>
        grupos.ToDictionary(
            static g => g.Key,
            g => (IReadOnlyList<OcorrenciaDeGrupoInscricao>)
                [.. g.Value.Select(o => new OcorrenciaDeGrupoInscricao(o.Id, EmClaroNaOcorrencia(o.Respostas)))],
            StringComparer.Ordinal);

    private Dictionary<string, JsonElement> EmClaroNaOcorrencia(IReadOnlyDictionary<string, JsonElement> respostas) =>
        RespostasPorCifra(respostas, false).Where(r => !EhCpf(r.Key))
            .ToDictionary(static r => r.Key, static r => r.Value, StringComparer.Ordinal);
}
