namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>
/// O parecer sobre a classificação que nenhum outro substituiu, com o que o cálculo em que ele foi dado concluiu sobre a inscrição. Pode
/// não valer mais para o cálculo mais recente: quem diz é <see cref="PareceresQueValem"/>.
/// </summary>
public sealed record ParecerVigenteDaClassificacao(ParecerDaClassificacao Parecer, InscricaoNoCalculo Avaliada);
