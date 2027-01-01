namespace Unifesspa.UniPlus.Selecao.Domain.Services;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Exigencias;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Diz quais documentos e dados uma etapa analisa, na versão da configuração informada. Os dados são os da condição do público dela, que
/// a própria etapa declara, e os das condições das exigências dela que se aplicam à pessoa. O que não se resolve não abre nada, e o dado
/// de que outro se calcula não entra por causa dele. O documento que a banca só confere abre também o dado da condição dele. O CPF
/// e os dados das pessoas da família só são analisados pela banca que os vê, ainda que uma condição os cite ou um documento os comprove.
/// </summary>
internal sealed class DadosQueAEtapaAnalisa
{
    private readonly PredicadoDnf? _publico;
    private readonly ExigenciasDaBanca _exigencias;
    private readonly DocumentoExigido[] _documentos;
    private readonly RegrasDeComprovacaoDaVersao _regras;
    private readonly IReadOnlyList<DadoColetado> _campos;
    private readonly IReadOnlyDictionary<string, ClassificacaoDeProtecao> _derivados;
    private readonly DadosDeFasePosterior _deFasePosterior;
    private readonly HashSet<string> _cpfs;

    /// <param name="publico">A condição que diz quem passa pela etapa; nula quando todos passam.</param>
    /// <param name="exigencias">As exigências cujos documentos se veem, com as que só se conferem à parte.</param>
    /// <param name="configuracao">A configuração publicada na versão.</param>
    /// <param name="derivados">A classe, congelada na versão, de cada dado que o sistema calcula.</param>
    /// <param name="deFasePosterior">O que só se conhece depois da fase da etapa: a exigência que depende disso não se decide nela.</param>
    internal DadosQueAEtapaAnalisa(PredicadoDnf? publico, ExigenciasDaBanca exigencias,
        ConfiguracaoPublicada configuracao, IReadOnlyDictionary<string, ClassificacaoDeProtecao> derivados, DadosDeFasePosterior deFasePosterior)
    {
        _publico = publico;
        _exigencias = exigencias;
        _regras = RegrasDeComprovacaoDaVersao.DaConfiguracaoPublicada(configuracao.Exigencias.RegrasDeComprovacao);
        _documentos = [.. _regras.Exigencias().Where(exigencia => exigencias.Abre(exigencia.Id)).DistinctBy(static exigencia => exigencia.Id)];
        _campos = configuracao.Coleta.Campos;
        _derivados = derivados;
        _deFasePosterior = deFasePosterior;
        _cpfs = _campos.Where(EhCpf).Select(static campo => campo.DadoCodigo).ToHashSet(StringComparer.Ordinal);
        CamposDosFamiliares = CamposQueIdentificam(configuracao.Coleta.GruposColetados);
        DadosComprovados = _documentos.Where(static exigencia => exigencia.DadosComprovados.Length > 0)
            .ToDictionary(static exigencia => exigencia.Id, exigencia => ComprovadosPor(exigencia, configuracao.Coleta));
    }

    /// <summary>Se a banca vê o CPF e as pessoas da família.</summary>
    internal bool MostraCpfEFamilia => _exigencias.MostraCpfEFamilia;

    /// <summary>
    /// Por grupo do formulário, os campos do nome e do CPF de cada pessoa de quem a banca vê documento, pelo formato que a versão deu a eles;
    /// nulo o que o grupo não pergunta. Vazio para a banca que não vê as pessoas da família.
    /// </summary>
    internal IReadOnlyDictionary<string, (string? Nome, string? Cpf)> CamposDosFamiliares { get; }

    /// <summary>
    /// Os dados com que a banca identifica a pessoa candidata, dos que a versão coleta: os nomes, com a escolha de usar o social, e o
    /// CPF, para a banca que o vê.
    /// </summary>
    internal IEnumerable<string> DadosDeIdentificacao =>
        PreferenciaDoNome.DadosDoNome.Concat(MostraCpfEFamilia ? [ConjuntoBasicoDaInscricao.Cpf] : [])
            .Where(dado => _campos.Any(campo => string.Equals(campo.DadoCodigo, dado, StringComparison.Ordinal)));

    private Dictionary<string, (string? Nome, string? Cpf)> CamposQueIdentificam(IReadOnlyList<GrupoColetado> grupos)
    {
        if (!MostraCpfEFamilia) return [];
        IReadOnlyCollection<string> comDocumento = GruposComDocumento(_exigencias.Abre);
        return grupos.Where(grupo => comDocumento.Contains(grupo.Codigo)).DistinctBy(static grupo => grupo.Codigo)
            .ToDictionary(static grupo => grupo.Codigo, static grupo => (
                grupo.Subitens.FirstOrDefault(EhNomeDePessoa)?.DadoCodigo, grupo.Subitens.FirstOrDefault(EhCpf)?.DadoCodigo), StringComparer.Ordinal);
    }

    /// <summary>
    /// Por exigência que a banca abre, os dados que a versão declara que o documento comprova e que cabem à banca. O dado de familiar traz
    /// os grupos em que se lê, nenhum quando o documento não se repete por pessoa; o da pessoa candidata os traz nulos.
    /// </summary>
    internal IReadOnlyDictionary<Guid, IReadOnlyList<(string Dado, IReadOnlyList<string>? Grupos)>> DadosComprovados { get; }

    private IReadOnlyList<(string Dado, IReadOnlyList<string>? Grupos)> ComprovadosPor(DocumentoExigido exigencia, ColetaDeclarada coleta)
    {
        IReadOnlyCollection<string> repetidos = GruposComDocumento(id => id == exigencia.Id);
        HashSet<string> daPessoa = [.. coleta.Itens.Select(static campo => campo.DadoCodigo),
            .. _derivados.Keys.Where(static dado => !IdadeDoMembro.EhCalculado(dado))];
        return [.. exigencia.DadosComprovados
            .Select(dado => (Dado: dado, Grupos: GruposComODado(dado, coleta.GruposColetados.Where(grupo => repetidos.Contains(grupo.Codigo)))))
            .Select(lido => (lido.Dado, Grupos: lido.Grupos.Count == 0 && daPessoa.Contains(lido.Dado) ? null : lido.Grupos))
            .Where(lido => CabeABanca(lido.Dado, deFamiliar: lido.Grupos is not null))];
    }

    private static IReadOnlyList<string> GruposComODado(string dado, IEnumerable<GrupoColetado> grupos) =>
        [.. grupos.Where(grupo => IdadeDoMembro.EhCalculado(dado)
                || grupo.Subitens.Any(campo => string.Equals(campo.DadoCodigo, dado, StringComparison.Ordinal)))
            .Select(static grupo => grupo.Codigo).Distinct(StringComparer.Ordinal)];

    private IReadOnlyCollection<string> GruposComDocumento(Func<Guid, bool> incluir) =>
        new ColetorDeCitacoes(new DefinicaoFormulario([], [], []), incluir).Coletar(_regras.RegrasSemGrupo).Repetidos;

    private static bool EhNomeDePessoa(DadoColetado campo) =>
        string.Equals(campo.Formato, FormatoTexto.NomePessoa.Codigo(), StringComparison.Ordinal);

    private static bool EhCpf(DadoColetado campo) => ConjuntoBasicoDaInscricao.EhCpf(campo.DadoCodigo, campo.Formato);

    /// <summary>
    /// As exigências cujos documentos a etapa analisa. A etapa de conferência que tem produtora confere tudo o que os formulários dela
    /// pedem, menos os de recurso; as demais analisam as exigências que a versão liga a elas.
    /// </summary>
    internal static HashSet<Guid> ExigenciasDaEtapa(ConfiguracaoPublicada configuracao, Guid etapaId)
    {
        EtapaProcesso? conferencia = configuracao.Avaliacao.Etapas.FirstOrDefault(etapa => etapa.Id == etapaId && etapa.Vinculos.TemProdutora);
        Func<DocumentoExigido, bool> analisa = conferencia is null
            ? exigencia => exigencia.ExigidoNaEtapaId == etapaId
            : PedidaPelaProdutora(configuracao, conferencia);
        return [.. configuracao.Exigencias.DocumentosExigidos.Where(analisa).Select(static exigencia => exigencia.Id)];
    }

    /// <summary>Se a exigência é pedida por um formulário de recurso, que não entra no que a etapa confere.</summary>
    internal static Func<DocumentoExigido, bool> PedidaEmRecurso(ConfiguracaoPublicada configuracao)
    {
        IReadOnlySet<CodigoDoFormulario> deRecurso = FormulariosDosRecursos.Codigos(
            configuracao.Cronograma.CronogramaFases, configuracao.Avaliacao.Etapas);
        return exigencia => deRecurso.Contains(exigencia.FormularioCodigo);
    }

    private static Func<DocumentoExigido, bool> PedidaPelaProdutora(ConfiguracaoPublicada configuracao, EtapaProcesso conferencia)
    {
        Func<DocumentoExigido, bool> emRecurso = PedidaEmRecurso(configuracao);
        HashSet<CodigoDoFormulario> conferidos = [.. FormulariosDaProdutora.De(conferencia.Vinculos, configuracao.Coleta, configuracao.Cronograma)
            .Select(static par => par.Formulario.Codigo)];
        return exigencia => conferidos.Contains(exigencia.FormularioCodigo) && !emRecurso(exigencia);
    }

    /// <summary>
    /// O que o público e as exigências dos documentos que a banca abre citam, da pessoa candidata e de cada membro, com o que citam as
    /// demais dos grupos em que basta parte dos documentos: sem avaliá-las não se sabe se um documento aparece nem se está dispensado.
    /// </summary>
    internal DependenciasDaInscricao.CitacoesDosGatilhos CitacoesDosDocumentos(DefinicaoFormulario formulario)
    {
        DependenciasDaInscricao.CitacoesDosGatilhos dasExigencias = new ColetorDeCitacoes(formulario, ExigenciasQueDecidemADispensa().Contains)
            .Coletar(_regras.RegrasSemGrupo).ComAIdadeDeCadaMembro();
        return dasExigencias with { DoCandidato = [.. dasExigencias.DoCandidato.Union(_publico?.DadosCitados ?? [], StringComparer.Ordinal)] };
    }

    /// <summary>
    /// A classe de cada dado da pessoa que a avaliação dos documentos cita, inclusive o que só se lê para saber se a exigência se aplica e
    /// não é mostrado, a dos dados que identificam a pessoa candidata e as da família e a dos que os documentos comprovam; o que a versão não
    /// classifica conta como sensível. A modalidade da convocação fica fora: ela já está no próprio cadastro.
    /// </summary>
    internal IEnumerable<ClassificacaoDeProtecao> ClassesDosDados()
    {
        HashSet<Guid> avaliadas = ExigenciasQueDecidemADispensa();
        return _regras.Exigencias().Where(exigencia => avaliadas.Contains(exigencia.Id))
            .SelectMany(static exigencia => exigencia.Condicoes).Select(static condicao => condicao.Dado)
            .Concat(_publico?.DadosCitados ?? []).Concat(DadosDeIdentificacao)
            .Concat(CamposDosFamiliares.Values.SelectMany(static campos => new[] { campos.Nome, campos.Cpf }).OfType<string>())
            .Concat(DadosComprovados.Values.SelectMany(static comprovados => comprovados).Select(static comprovado => comprovado.Dado))
            .Except([ModalidadeDoCandidato.DadoDaConvocacao], StringComparer.Ordinal)
            .Select(dado => ClassificacoesDeProtecao.Resolvida(ProtecaoDasExigencias.NivelDoDado(_campos, _derivados, dado))).Distinct();
    }

    /// <summary>A classe dos documentos que se veem, com os que só se conferem.</summary>
    internal IEnumerable<ClassificacaoDeProtecao> ClassesDosDocumentos() =>
        _documentos.Select(static exigencia => exigencia.ClassificacaoProtecao).Distinct();

    /// <summary>
    /// Os documentos exigidos da pessoa, com a situação de cada um diante do que ela apresentou, e os dados analisados. O que ainda não se
    /// sabe se é exigido vem indicado, sem dado. Quem não é do público da etapa não tem documento nem dado.
    /// </summary>
    /// <param name="formulario">O formulário avaliado da inscrição, com os dados da pessoa candidata e os de cada membro.</param>
    /// <param name="apresentacoes">O que a pessoa apresentou em cada exigência.</param>
    /// <param name="exigenciasSemVinculo">As exigências avaliadas sem o vínculo ativo de graduação.</param>
    /// <returns>A falha da avaliação: a lista sem ela pareceria completa.</returns>
    internal Result<DocumentosDaEtapa> ApurarComDocumentos(
        AvaliacaoFormulario formulario, IReadOnlyDictionary<Guid, IReadOnlyList<ApresentacaoDocumento>> apresentacoes, IReadOnlySet<Guid> exigenciasSemVinculo)
    {
        ExigenciasQueAguardamDados bloqueadas = ExigenciasDeFasePosterior.NaEtapa(_regras, formulario, _deFasePosterior, exigenciasSemVinculo);
        Result<ComprovacaoDoCadastro> comprovacao = ComprovacaoDoCadastro.De(_regras, formulario, apresentacoes, bloqueadas, exigenciasSemVinculo);
        if (comprovacao.IsFailure) return Result<DocumentosDaEtapa>.Failure(comprovacao.Error!);
        Result<IReadOnlyList<DocumentoAvaliado>> avaliados = AvaliacaoDaInscricao.AvaliarDocumentos(_regras, formulario, apresentacoes, bloqueadas, exigenciasSemVinculo);
        return avaliados.IsFailure
            ? Result<DocumentosDaEtapa>.Failure(avaliados.Error!)
            : Result<DocumentosDaEtapa>.Success(ConformeOPublico(formulario, avaliados.Value!, comprovacao.Value!));
    }

    private DocumentosDaEtapa ConformeOPublico(
        AvaliacaoFormulario formulario, IReadOnlyList<DocumentoAvaliado> avaliados, ComprovacaoDoCadastro comprovacao)
    {
        Ternario publico = _publico?.Avaliar(formulario.Dados) ?? Ternario.Verdadeiro;
        if (publico == Ternario.Falso) return DocumentosDaEtapa.Nenhum(comprovacao);

        DocumentoAvaliado[] vistos = [.. avaliados.Where(documento =>
            _exigencias.Abre(documento.Documento.Id) && documento.Situacao != SituacaoDoDocumento.NaoExigido)];
        return publico == Ternario.Verdadeiro
            ? new(vistos, DadosDe(formulario, vistos), PublicoIndefinido: false, comprovacao) { Dispensados = Dispensados(formulario, avaliados) }
            : new(vistos, DadosAnalisados.Nenhum, PublicoIndefinido: true, comprovacao);
    }

    // Só a banca que vê as pessoas da família confere o que deixou de ser pedido.
    private IReadOnlyList<DocumentoDispensado>? Dispensados(AvaliacaoFormulario formulario, IReadOnlyList<DocumentoAvaliado> avaliados) =>
        MostraCpfEFamilia
            ? new DocumentosDispensadosPorResposta(formulario, Membros(formulario),
                    _campos.Select(static campo => campo.DadoCodigo).ToHashSet(StringComparer.Ordinal))
                .Entre(avaliados.Where(documento => _exigencias.Abre(documento.Documento.Id)), _exigencias.DaEtapa)
            : null;

    private DadosAnalisados DadosDe(AvaliacaoFormulario formulario, DocumentoAvaliado[] vistos) => Reunir(formulario.Dados,
        (_publico?.DadosCitados ?? []).Select(static dado => (Dado: dado, Membro: (MembroDoGrupo?)null))
            .Concat(DadosDosDocumentos([.. vistos.Where(DocumentosDaEtapa.SeAplica)], Membros(formulario)))
            .Where(citado => CabeABanca(citado.Dado, deFamiliar: citado.Membro is not null)));

    private bool CabeABanca(string dado, bool deFamiliar) => MostraCpfEFamilia || (!deFamiliar && !_cpfs.Contains(dado));

    // As que se veem e, no grupo que se cumpre com parte dos documentos, as que estão com elas, ainda que a banca não as veja.
    private HashSet<Guid> ExigenciasQueDecidemADispensa() =>
    [
        .. _documentos.Select(static exigencia => exigencia.Id),
        .. _regras.RegrasSemGrupo.SelectMany(static regra => regra.EnumerarRegraEItens())
            .Where(static regra => regra.Forma == FormaDeComprovacao.QuantidadeMinimaDeItens)
            .Select(static grupo => DocumentosDe(grupo).Select(static exigencia => exigencia.Id).ToArray())
            .Where(grupo => grupo.Any(_exigencias.Abre)).SelectMany(static grupo => grupo),
    ];

    private static IEnumerable<DocumentoExigido> DocumentosDe(RegraDeComprovacao regra) =>
        regra.EnumerarRegraEItens().Select(static item => item.DocumentoExigido).OfType<DocumentoExigido>();

    private static Dictionary<(string Grupo, string Ocorrencia), OcorrenciaDoGrupo> Membros(AvaliacaoFormulario formulario) =>
        AvaliacaoDaInscricao.OcorrenciasVisiveis(formulario)
            .SelectMany(static grupo => grupo.Value.Select(membro => (Grupo: grupo.Key, Membro: membro)))
            .ToDictionary(static item => (item.Grupo, item.Membro.OcorrenciaId), static item => item.Membro);

    private static IEnumerable<(string Dado, MembroDoGrupo? Membro)> DadosDosDocumentos(
        IReadOnlyList<DocumentoAvaliado> documentos, Dictionary<(string Grupo, string Ocorrencia), OcorrenciaDoGrupo> membros) =>
        documentos.SelectMany(documento => DadosDaExigencia(
            documento.Documento,
            documento is { GrupoCodigo: { } grupo, OcorrenciaId: { } ocorrencia }
                ? new MembroDoGrupo((grupo, ocorrencia), membros[(grupo, ocorrencia)].Atributos)
                : null));

    private static IEnumerable<(string Dado, MembroDoGrupo? Membro)> DadosDaExigencia(DocumentoExigido exigencia, MembroDoGrupo? membro) =>
        exigencia.Condicoes.Select(static condicao => condicao.Dado)
            .Select(dado => (dado, membro is not null && membro.Dados.ContainsKey(dado) ? membro : null));

    private static DadosAnalisados Reunir(
        IReadOnlyDictionary<string, DadoResolvido> dados, IEnumerable<(string Dado, MembroDoGrupo? Membro)> citados)
    {
        ILookup<(string Grupo, string OcorrenciaId)?, string> resolvidos = citados
            .Where(citado => (citado.Membro?.Dados ?? dados).GetValueOrDefault(citado.Dado)?.Estado == EstadoDado.Resolvido)
            .ToLookup(static citado => citado.Membro?.Chave, static citado => citado.Dado);
        return new(
            resolvidos[null].ToHashSet(StringComparer.Ordinal),
            resolvidos.Where(static membro => membro.Key is not null).ToDictionary(
                static membro => membro.Key!.Value, static membro => (IReadOnlySet<string>)membro.ToHashSet(StringComparer.Ordinal)));
    }

    private sealed record MembroDoGrupo((string Grupo, string OcorrenciaId) Chave, IReadOnlyDictionary<string, DadoResolvido> Dados);
}
