namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using System.Text.Json;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// O que a pessoa preenche de um formulário para uma convocação, separado do que respondeu na inscrição (ADR-0187): a versão
/// do edital é a da chamada, e não a da inscrição. As respostas e as pessoas valem para a inscrição, e por isso abrem com o
/// que outra convocação já tenha guardado do mesmo formulário; os aceites são só desta convocação.
/// </summary>
public sealed class PreenchimentoDaConvocacao
{
    private readonly TitularDaInscricao _titular;
    private readonly bool _enviadoEmAlgumaConvocacao;

    private PreenchimentoDaConvocacao(Inscricao inscricao, ConvocacaoDoPreenchimento convocacao, string formularioCodigo,
        FormularioDaInscricao conteudo, IReadOnlyCollection<SituacaoDoPreenchimentoDaConvocacao> situacoes)
    {
        InscricaoId = inscricao.Id;
        _titular = inscricao.Titular;
        Convocacao = convocacao;
        FormularioCodigo = formularioCodigo;
        Conteudo = conteudo;
        _enviadoEmAlgumaConvocacao = situacoes.Any(s => s.FormularioCodigo == formularioCodigo && s.Situacao == SituacaoDoPreenchimento.Enviado);
    }

    public Guid InscricaoId { get; }

    public ConvocacaoDoPreenchimento Convocacao { get; }

    public string FormularioCodigo { get; }

    public FormularioDaInscricao Conteudo { get; private set; }

    /// <param name="inscricao">A inscrição convocada.</param>
    /// <param name="convocacao">A convocação que pede o formulário.</param>
    /// <param name="formularioCodigo">O formulário.</param>
    /// <param name="guardado">O que já está guardado dele. O que a versão da chamada não pergunta fica de fora, sem se apagar.</param>
    /// <param name="situacoes">Em que ponto está cada formulário que a inscrição já preencheu para alguma convocação.</param>
    /// <param name="admitidas">O que o formulário admite como resposta na versão da chamada.</param>
    public static PreenchimentoDaConvocacao Abrir(Inscricao inscricao, ConvocacaoDoPreenchimento convocacao, string formularioCodigo,
        PreenchimentoDoCandidato guardado, IReadOnlyCollection<SituacaoDoPreenchimentoDaConvocacao> situacoes, RespostasAdmitidas admitidas)
    {
        ArgumentNullException.ThrowIfNull(inscricao);
        ArgumentNullException.ThrowIfNull(convocacao);
        ArgumentException.ThrowIfNullOrWhiteSpace(formularioCodigo);
        ArgumentNullException.ThrowIfNull(guardado);
        ArgumentNullException.ThrowIfNull(situacoes);
        ArgumentNullException.ThrowIfNull(admitidas);

        return new(inscricao, convocacao, formularioCodigo, ConteudoAdmitido(convocacao, guardado, admitidas), situacoes);
    }

    /// <summary>As recusas que não dependem das respostas: o prazo e o formulário já enviado.</summary>
    public IReadOnlyList<FieldError> RecusasDoMomento(MomentoDoRascunho momento)
    {
        ArgumentNullException.ThrowIfNull(momento);

        return RascunhoDaConvocacao.Recusas(momento.Prazo, _enviadoEmAlgumaConvocacao, momento.Agora, momento.Fuso);
    }

    /// <summary>
    /// Guarda as respostas sem enviar. A resposta ausente fica como estava, a nula é retirada, o grupo recebido substitui a
    /// lista de pessoas e os aceites são substituídos. Não cobra obrigatórios, o que é do envio. As recusas do momento e as
    /// das respostas são independentes e saem juntas.
    /// </summary>
    public Result SalvarRascunho(PreenchimentoDoCandidato recebido, RespostasAdmitidas admitidas, MomentoDoRascunho momento)
    {
        Result<FormularioDaInscricao> salvo = Conteudo.Salvar(recebido, admitidas, _titular);
        FieldError[] recusas = [.. RecusasDoMomento(momento), .. salvo.Errors];
        if (recusas.Length > 0)
        {
            return Result.ValidationFailure(recusas);
        }

        Conteudo = salvo.Value!;
        return Result.Success();
    }

    private static FormularioDaInscricao ConteudoAdmitido(
        ConvocacaoDoPreenchimento convocacao, PreenchimentoDoCandidato guardado, RespostasAdmitidas admitidas) =>
        FormularioDaInscricao.Reidratar(convocacao.VersaoConfiguracaoId,
            guardado.ComRespostasAdmitidas(admitidas).ComGruposAdmitidos(admitidas),
            new Dictionary<string, JsonElement>(StringComparer.Ordinal), admitidas.Definicoes, admitidas.Formularios);
}
