namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>O que o envio aceito de um formulário de convocação decide sobre os documentos dele.</summary>
/// <param name="Enviado">O preenchimento, já enviado.</param>
/// <param name="PreenchimentoId">O registro dele.</param>
/// <param name="Correcoes">A correção pendente do formulário nesta convocação; sem o formulário, é o primeiro envio dela.</param>
/// <param name="ArquivosAceitos">Os arquivos que contam neste envio.</param>
/// <param name="Configuracao">As exigências na versão da chamada.</param>
public sealed record DocumentosDoEnvio(
    PreenchimentoDaConvocacao Enviado, Guid PreenchimentoId, CorrecoesDaInscricao Correcoes,
    IReadOnlySet<Guid> ArquivosAceitos, ConfiguracaoAvaliavel Configuracao);
