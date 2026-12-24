namespace Unifesspa.UniPlus.Selecao.Application.DTOs.ResultadoDaChamada;

using System.ComponentModel;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>Em que ponto está o resultado preliminar de uma chamada.</summary>
public enum SituacaoDoResultadoPreliminar
{
    /// <summary>Os convocados ainda podem enviar.</summary>
    [CodigoDeContrato("EM_ENVIO", "Em envio", Descricao = "O período de envio da chamada, ou o de um formulário dela, ainda não terminou.")]
    EmEnvio,

    /// <summary>O envio terminou, e o resultado ainda não foi publicado.</summary>
    [CodigoDeContrato("EM_AVALIACAO", "Em avaliação", Descricao = "O período de envio terminou, e o resultado do ciclo ainda não foi publicado.")]
    EmAvaliacao,

    /// <summary>O resultado do ciclo vigente foi publicado.</summary>
    [CodigoDeContrato("PUBLICADO", "Publicado", Descricao = "O resultado preliminar da chamada foi publicado no ciclo vigente.")]
    Publicado,
}

/// <summary>O resultado preliminar consolidado de uma chamada, sem nenhum dado de pessoa.</summary>
public sealed record ResultadoPreliminarDaChamadaDto(
    [property: Description("Identificador da fase na versão vigente do edital, o mesmo das rotas da fase.")]
    Guid FaseId,
    string FaseNome,
    Guid ChamadaId,
    [property: Description("Número da chamada na fase.")]
    int ChamadaNumero,
    [property: Description("Ciclo do resultado: 1 até uma retificação exigir novo resultado, depois o ciclo seguinte.")]
    int Ciclo,
    ProdutoDoResultadoPreliminarDto Produto,
    CodigoComRotulo<SituacaoDoResultadoPreliminar> Situacao);

/// <summary>O resultado que a versão do edital seguida pela chamada declara publicar.</summary>
public sealed record ProdutoDoResultadoPreliminarDto(Guid ProdutoId, string Nome);
