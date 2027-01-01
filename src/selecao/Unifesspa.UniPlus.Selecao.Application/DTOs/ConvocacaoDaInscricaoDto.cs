namespace Unifesspa.UniPlus.Selecao.Application.DTOs;

using Domain.Enums;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;

/// <summary>Uma convocação de quem chama e os formulários que a chamada pede.</summary>
/// <param name="Id">A convocação.</param>
/// <param name="NumeroDaChamada">O número da chamada no processo.</param>
/// <param name="FaseChave">A fase do cronograma a que a chamada pertence.</param>
/// <param name="OfertaCursoId">A oferta de curso pela qual a pessoa foi convocada.</param>
/// <param name="NomeDoCurso">
/// Essa oferta como o edital a descreve na versão fixada na chamada: curso, grau, unidade, cidade e turno.
/// </param>
/// <param name="ModalidadeCodigo">O código da modalidade pela qual a pessoa foi convocada.</param>
/// <param name="ModalidadeNome">O nome dessa modalidade.</param>
/// <param name="Formularios">Os formulários obrigatórios da fase, cada um com o prazo de envio.</param>
public sealed record ConvocacaoDaInscricaoDto(
    Guid Id,
    int NumeroDaChamada,
    string FaseChave,
    Guid OfertaCursoId,
    string NomeDoCurso,
    string ModalidadeCodigo,
    string ModalidadeNome,
    IReadOnlyList<FormularioDaConvocacaoResumoDto> Formularios,
    bool TemParecerPreliminar);

/// <summary>Um formulário pedido pela chamada: o prazo em que se envia e em que ponto está.</summary>
/// <param name="Codigo">O código do formulário.</param>
/// <param name="Titulo">O título do formulário; nulo quando o edital não declarou.</param>
/// <param name="InicioDoEnvio">O início do prazo de envio.</param>
/// <param name="FimDoEnvio">O fim do prazo de envio.</param>
/// <param name="SituacaoDoPrazo">Se o prazo ainda não abriu, está aberto ou se encerrou, pelo relógio do servidor.</param>
/// <param name="Situacao">Rascunho ou enviado nesta convocação; nulo quando nada foi guardado.</param>
/// <param name="EnviadoEm">O instante do envio nesta convocação; nulo se não houve.</param>
/// <param name="JaEnviado">Se o formulário já foi enviado, nesta convocação ou em outra da inscrição.</param>
/// <param name="AceitaRascunho">Se as respostas podem ser guardadas agora sem enviar.</param>
/// <param name="NumeroDoUltimoComprovante">
/// O número do último comprovante do formulário nesta convocação; nulo se ela nunca o enviou.
/// </param>
/// <param name="AlteracaoNaoEnviada">
/// Se há arquivo acrescentado ou retirado depois do último envio nesta convocação, que só vale no próximo.
/// </param>
/// <param name="AceitaEnvio">
/// Se o envio é aceito agora, pelo prazo, por outra convocação e pela análise do cadastro. O envio confere de novo.
/// </param>
/// <param name="ImpedimentosDoEnvio">Por que o envio não é aceito, com os mesmos códigos do envio; vazia quando é.</param>
/// <param name="ItensComPedidoDeReenvio">Quantos documentos e dados do formulário tiveram reenvio pedido.</param>
/// <param name="ItensAReenviar">Quantos deles ainda aguardam o reenvio no prazo.</param>
public sealed record FormularioDaConvocacaoResumoDto(
    string Codigo,
    string? Titulo,
    DateTimeOffset? InicioDoEnvio,
    DateTimeOffset? FimDoEnvio,
    CodigoComRotulo<SituacaoDoPrazoDeEnvio> SituacaoDoPrazo,
    CodigoComRotulo<SituacaoDoPreenchimento>? Situacao,
    DateTimeOffset? EnviadoEm,
    bool JaEnviado,
    bool AceitaRascunho,
    int? NumeroDoUltimoComprovante,
    bool AlteracaoNaoEnviada,
    bool AceitaEnvio,
    IReadOnlyList<ImpedimentoDoEnvioDto> ImpedimentosDoEnvio,
    int ItensComPedidoDeReenvio,
    int ItensAReenviar);

public sealed record ImpedimentoDoEnvioDto(string Codigo, string Mensagem);
