namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// As exigências de documento que valem para um cadastro, pelas respostas da pessoa candidata: quais o envio atendeu e quais ficam sem
/// atender conforme o que a banca aceita.
/// </summary>
/// <remarks>Guarda respostas da pessoa candidata, e por isso não expõe nenhuma propriedade pública.</remarks>
public sealed record ComprovacaoDoCadastro
{
    private readonly RegrasDeComprovacaoDaVersao _regras;
    private readonly AvaliacaoFormulario _formulario;
    private readonly IReadOnlyDictionary<Guid, IReadOnlyList<ApresentacaoDocumento>> _apresentacoes;
    private readonly ExigenciasQueAguardamDados _exigenciasDeFasePosterior;
    private readonly IReadOnlySet<Guid>? _exigenciasSemVinculo;
    private readonly ResultadoDaComprovacao _peloEnvio;

    private ComprovacaoDoCadastro(RegrasDeComprovacaoDaVersao regras, AvaliacaoFormulario formulario,
        IReadOnlyDictionary<Guid, IReadOnlyList<ApresentacaoDocumento>> apresentacoes,
        ExigenciasQueAguardamDados exigenciasDeFasePosterior, ResultadoDaComprovacao peloEnvio, IReadOnlySet<Guid>? exigenciasSemVinculo)
    {
        _regras = regras;
        _formulario = formulario;
        _apresentacoes = apresentacoes;
        _exigenciasDeFasePosterior = exigenciasDeFasePosterior;
        _exigenciasSemVinculo = exigenciasSemVinculo;
        _peloEnvio = peloEnvio;
    }

    /// <param name="regras">As regras de comprovação da versão da configuração que a chamada segue.</param>
    /// <param name="formulario">As respostas da pessoa candidata, já avaliadas.</param>
    /// <param name="apresentacoes">Os documentos enviados, por exigência.</param>
    /// <param name="exigenciasDeFasePosterior">As exigências que dependem de um dado que só se conhece em outra fase; a falta delas não conta para o resultado.</param>
    /// <param name="exigenciasSemVinculo">As exigências avaliadas sem o vínculo ativo de graduação.</param>
    /// <returns>As recusas da avaliação das regras, quando elas ou as ocorrências do formulário são inválidas.</returns>
    public static Result<ComprovacaoDoCadastro> De(
        RegrasDeComprovacaoDaVersao regras, AvaliacaoFormulario formulario,
        IReadOnlyDictionary<Guid, IReadOnlyList<ApresentacaoDocumento>> apresentacoes, ExigenciasQueAguardamDados exigenciasDeFasePosterior, IReadOnlySet<Guid>? exigenciasSemVinculo = null)
    {
        ArgumentNullException.ThrowIfNull(regras);
        ArgumentNullException.ThrowIfNull(formulario);
        ArgumentNullException.ThrowIfNull(apresentacoes);
        ArgumentNullException.ThrowIfNull(exigenciasDeFasePosterior);
        Result<ResultadoDaComprovacao> peloEnvio = AvaliacaoDaInscricao.AvaliarComprovacao(regras, formulario, apresentacoes, exigenciasDeFasePosterior, exigenciasSemVinculo);
        return peloEnvio.IsFailure
            ? Result<ComprovacaoDoCadastro>.Failure(peloEnvio.Error!)
            : Result<ComprovacaoDoCadastro>.Success(new(regras, formulario, apresentacoes, exigenciasDeFasePosterior, peloEnvio.Value!, exigenciasSemVinculo));
    }

    public override string ToString() => nameof(ComprovacaoDoCadastro);

    /// <summary>O documento que a exigência pede, na versão da configuração que a chamada segue; nulo quando ela não está nas regras.</summary>
    internal DocumentoExigido? DocumentoDa(Guid exigenciaId) => RegraDa(exigenciaId)?.DocumentoExigido;

    /// <summary>A regra que pede o documento da exigência; nula quando ela não está nas regras.</summary>
    internal RegraDeComprovacao? RegraDa(Guid exigenciaId) => _regras.RegrasSemGrupo.SelectMany(static regra => regra.EnumerarRegraEItens())
        .FirstOrDefault(regra => regra.DocumentoExigidoId == exigenciaId);

    internal bool AguardaOutraFase(Guid exigenciaId, string? ocorrenciaId) => _exigenciasDeFasePosterior.Aguarda(exigenciaId, ocorrenciaId);

    /// <summary>Se o que foi enviado deixa a exigência sem atender e a falta dela muda o resultado.</summary>
    internal bool FaltaNoEnvio(Guid exigenciaId, string? ocorrenciaId) =>
        _peloEnvio.RegrasNaoAtendidas.Any(naoAtendida => naoAtendida.Cobra(exigenciaId, ocorrenciaId));

    /// <summary>
    /// Se o documento da regra foi enviado na quantidade e com a distinção pedidas. Vale também quando falta dado para saber se a exigência se
    /// aplica: a avaliação do envio não a dá por cumprida, mas a pessoa candidata não pode ser indeferida por falta do que apresentou.
    /// </summary>
    internal bool Apresentada(RegraDeComprovacao regraDeDocumento, string? ocorrenciaId) =>
        regraDeDocumento.AtendidaPor(_apresentacoes.GetValueOrDefault(regraDeDocumento.DocumentoExigido!.Id, []), ocorrenciaId);

    /// <summary>
    /// As regras que ficam sem atender quando só valem as exigências aceitas. A exigência que aguarda dados de outra fase atende quando é
    /// aceita; quando não é, não aparece entre elas.
    /// </summary>
    internal IReadOnlyList<RegraNaoAtendida> NaoAtendidas(ExigenciaCumprida aceita)
    {
        // As regras e as ocorrências já foram conferidas na avaliação do envio, e a recusa não depende do critério.
        ResultadoDaComprovacao resultado =
            AvaliacaoDaInscricao.AvaliarComprovacao(_regras, _formulario, aceita, _exigenciasDeFasePosterior, _exigenciasSemVinculo).Value!;
        return resultado.RegrasNaoAtendidas;
    }
}
