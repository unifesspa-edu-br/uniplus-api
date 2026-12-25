namespace Unifesspa.UniPlus.Selecao.Application.DTOs;

using System.ComponentModel;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>Se o resultado publicado de um item do edital tem de ser o do cálculo do sistema.</summary>
public enum ExigenciaDoCalculo
{
    [CodigoDeContrato("CALCULO_EXIGIDO", "O resultado publicado é o do cálculo")]
    CalculoExigido,

    [CodigoDeContrato("SEM_CALCULO_NO_SISTEMA", "O sistema não calcula esta classificação")]
    SemCalculoNoSistema,

    [CodigoDeContrato("CONFIGURACAO_INCOMPLETA", "A configuração do preenchimento das vagas está incompleta",
        Descricao = "O edital não declara como preencher as vagas ou declara regras que não combinam.")]
    ConfiguracaoIncompleta,
}

/// <summary>O que impede publicar o resultado de um item do edital no instante da consulta.</summary>
/// <param name="ContaPodeAbrirArquivos">Se quem consulta tem hoje o que abrir os arquivos do documento exige.</param>
/// <param name="Exigencia">Se o resultado publicado tem de ser o do cálculo.</param>
/// <param name="Causas">Por que o sistema não calcula, ou o que está incompleto na configuração; vazia quando o cálculo é exigido.</param>
/// <param name="CalculoId">O último cálculo do item no ciclo; no item já publicado, o que está ligado ao ato vigente.</param>
/// <param name="Documento">O último documento pedido no ciclo vigente; nulo quando nenhum foi pedido.</param>
/// <param name="ImpedimentosDaPrimeiraPublicacao">O que falta no cálculo e no documento; nulo no item já publicado.</param>
/// <param name="ConferidoEm">O instante a que a resposta se refere.</param>
public sealed record ImpedimentosDaPublicacaoDoResultadoDto(
    [property: Description("Se a conta pode abrir os arquivos: exige consultar os dados identificadores e os sensíveis na unidade da fase.")]
    bool ContaPodeAbrirArquivos,
    CodigoComRotulo<ExigenciaDoCalculo> Exigencia,
    [property: Description("Por que o sistema não calcula a classificação, ou o que está incompleto na configuração. Vazia quando o cálculo é exigido.")]
    IReadOnlyList<CausaDoImpedimentoDaPublicacaoDto> Causas,
    [property: Description("O último cálculo do item no ciclo vigente, ou nulo se não há ou não é exigido. No item já publicado, o cálculo ligado ao ato vigente, ou nulo se foi publicado sem cálculo; nunca o mais recente.")]
    Guid? CalculoId,
    [property: Description("O último documento pedido no ciclo vigente, em qualquer situação. Nulo quando nenhum foi pedido.")]
    DocumentoNosImpedimentosDaPublicacaoDto? Documento,
    [property: Description("O que falta no cálculo e no documento para a primeira publicação. Nulo quer dizer que não se aplica, porque o item já foi publicado no ciclo vigente. Lista vazia quer dizer que nada no cálculo nem no documento impede. As causas sobre o documento valem para a publicação que o usa. O que depende do preliminar e dos recursos está em podePublicar, na lista dos itens previstos.")]
    IReadOnlyList<CausaDoImpedimentoDaPublicacaoDto>? ImpedimentosDaPrimeiraPublicacao,
    DateTimeOffset ConferidoEm);

/// <summary>O último documento do resultado pedido para o item no ciclo vigente.</summary>
/// <param name="Id">O identificador do documento.</param>
/// <param name="Situacao">Em que pé está a geração.</param>
/// <param name="Atual">Se o documento ainda corresponde aos dados de agora.</param>
public sealed record DocumentoNosImpedimentosDaPublicacaoDto(
    Guid Id,
    CodigoComRotulo<SituacaoDoDocumentoDoResultado> Situacao,
    [property: Description("Se o documento ainda corresponde aos dados de agora. Nulo fora de PRONTO e no item já publicado.")]
    bool? Atual);

/// <summary>Uma razão que envolve o cálculo ou o documento do resultado, sem identificar inscrição.</summary>
/// <param name="Codigo">O mesmo código de erro da recusa.</param>
/// <param name="Mensagem">O texto para quem opera, com quantidades e nunca pessoas.</param>
public sealed record CausaDoImpedimentoDaPublicacaoDto(string Codigo, string Mensagem);
