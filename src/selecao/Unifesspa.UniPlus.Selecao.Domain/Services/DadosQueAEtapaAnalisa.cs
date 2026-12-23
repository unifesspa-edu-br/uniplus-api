namespace Unifesspa.UniPlus.Selecao.Domain.Services;

using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Exigencias;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Diz quais dados uma etapa analisa, na versão da configuração informada: os da condição do público dela, que a própria etapa
/// declara, e os das condições das exigências dela que se aplicam à pessoa, estes só quando o documento da mesma exigência tem ao
/// menos a proteção do dado. O que não se resolve não abre nada, e o dado de que outro se calcula não entra por causa dele.
/// </summary>
internal sealed class DadosQueAEtapaAnalisa
{
    private readonly PredicadoDnf? _publico;
    private readonly Dictionary<Guid, DocumentoExigido> _exigencias;
    private readonly RegrasDeComprovacaoDaVersao _regras;
    private readonly IReadOnlyList<DadoColetado> _campos;
    private readonly IReadOnlyDictionary<string, ClassificacaoDeProtecao> _derivados;

    /// <param name="etapa">A etapa da versão informada; dela saem o público e as exigências.</param>
    /// <param name="configuracao">A configuração publicada na versão.</param>
    /// <param name="derivados">A classe, congelada na versão, de cada dado que o sistema calcula.</param>
    internal DadosQueAEtapaAnalisa(
        EtapaProcesso etapa, ConfiguracaoPublicada configuracao, IReadOnlyDictionary<string, ClassificacaoDeProtecao> derivados)
    {
        _publico = etapa.CondicaoDoPublico;
        _regras = RegrasDeComprovacaoDaVersao.DaConfiguracaoPublicada(
            [.. configuracao.Exigencias.RegrasDeComprovacao.Where(static regra => regra.RegraQueContemId is null)]);
        _exigencias = _regras.RegrasSemGrupo.SelectMany(static regra => regra.EnumerarRegraEItens())
            .Select(static regra => regra.DocumentoExigido).OfType<DocumentoExigido>()
            .Where(exigencia => exigencia.ExigidoNaEtapaId == etapa.Id)
            .DistinctBy(static exigencia => exigencia.Id).ToDictionary(static exigencia => exigencia.Id);
        _campos = configuracao.Coleta.Campos;
        _derivados = derivados;
    }

    /// <summary>O que o público e as exigências da etapa citam, da pessoa candidata e de cada membro: só isso precisa ser lido.</summary>
    internal DependenciasDaInscricao.CitacoesDosGatilhos Citacoes(DefinicaoFormulario formulario)
    {
        DependenciasDaInscricao.CitacoesDosGatilhos dasExigencias =
            new ColetorDeCitacoes(formulario, _exigencias.ContainsKey).Coletar(_regras.RegrasSemGrupo).ComAIdadeDeCadaMembro();
        return dasExigencias with { DoCandidato = [.. dasExigencias.DoCandidato.Union(_publico?.DadosCitados ?? [], StringComparer.Ordinal)] };
    }

    /// <param name="formulario">O formulário avaliado da inscrição, com os dados da pessoa candidata e os de cada membro.</param>
    internal DadosAnalisados Apurar(AvaliacaoFormulario formulario)
    {
        if (_publico is not null && _publico.Avaliar(formulario.Dados) != Ternario.Verdadeiro) return DadosAnalisados.Nenhum;

        Result<IReadOnlyList<DocumentoAvaliado>> documentos = AvaliacaoDaInscricao.AvaliarDocumentos(
            _regras, formulario, EntradaDaAvaliacaoDaInscricao.SemApresentacoes);
        if (documentos.IsFailure) return DadosAnalisados.Nenhum;

        return Reunir(formulario.Dados, [
            .. (_publico?.DadosCitados ?? []).Select(static dado => (Dado: dado, Membro: (MembroDoGrupo?)null)),
            .. DadosDosDocumentos(documentos.Value!, Membros(formulario)),
        ]);
    }

    private static Dictionary<(string Grupo, string Ocorrencia), OcorrenciaDoGrupo> Membros(AvaliacaoFormulario formulario) =>
        AvaliacaoDaInscricao.OcorrenciasVisiveis(formulario)
            .SelectMany(static grupo => grupo.Value.Select(membro => (Grupo: grupo.Key, Membro: membro)))
            .ToDictionary(static item => (item.Grupo, item.Membro.OcorrenciaId), static item => item.Membro);

    private IEnumerable<(string Dado, MembroDoGrupo? Membro)> DadosDosDocumentos(
        IReadOnlyList<DocumentoAvaliado> documentos, Dictionary<(string Grupo, string Ocorrencia), OcorrenciaDoGrupo> membros) =>
        documentos.Where(static documento => SeAplica(documento.Situacao)).SelectMany(documento => DadosDaExigencia(
            documento.Documento.Id,
            documento is { GrupoCodigo: { } grupo, OcorrenciaId: { } ocorrencia }
                ? new MembroDoGrupo((grupo, ocorrencia), membros[(grupo, ocorrencia)].Atributos)
                : null));

    private static bool SeAplica(SituacaoDoDocumento situacao) =>
        situacao is SituacaoDoDocumento.Satisfeita or SituacaoDoDocumento.Pendente;

    private IEnumerable<(string Dado, MembroDoGrupo? Membro)> DadosDaExigencia(Guid exigenciaId, MembroDoGrupo? membro) =>
        _exigencias.TryGetValue(exigenciaId, out DocumentoExigido? exigencia)
            ? exigencia.Condicoes.Select(static condicao => condicao.Dado).Where(dado => DocumentoProtege(exigencia, dado))
                .Select(dado => (dado, membro is not null && membro.Dados.ContainsKey(dado) ? membro : null))
            : [];

    private bool DocumentoProtege(DocumentoExigido exigencia, string dado) =>
        ProtecaoDasExigencias.NivelDoDado(_campos, _derivados, dado) is { } nivel
        && ProtecaoDasExigencias.Protege(exigencia.ClassificacaoProtecao, nivel);

    private static DadosAnalisados Reunir(
        IReadOnlyDictionary<string, DadoResolvido> dados, IReadOnlyList<(string Dado, MembroDoGrupo? Membro)> citados)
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
