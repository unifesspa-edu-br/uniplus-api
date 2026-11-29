namespace Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;

/// <summary>
/// As marcas que dizem o que uma <see cref="Entities.FaseCanonica"/> faz no certame: se agrupa as
/// etapas pontuadas, se quem analisa um documento pode pedir o reenvio dele, se coleta inscrição,
/// se coleta a solicitação de isenção da taxa e se é organizada em chamadas.
/// </summary>
/// <remarks>
/// O valor já chega conferido por <see cref="SinalizadoresInformados"/>, e o cadastro o grava como
/// colunas da própria linha da fase. A Seleção decide pelas marcas que copia para o snapshot da fase, nunca pelo código (ADR-0113).
/// </remarks>
/// <param name="AgrupaEtapas">Verdadeiro quando a fase agrupa as etapas pontuadas — só a de avaliação.</param>
/// <param name="PermitePedidoDeReenvio">Verdadeiro quando, nas fases deste tipo, quem analisa um documento pode pedir que a pessoa candidata o reenvie.</param>
/// <param name="ColetaInscricao">Verdadeiro quando a fase coleta inscrições — decide o piso mínimo do cronograma quando a origem dos candidatos é inscrição própria.</param>
/// <param name="ColetaSolicitacaoIsencao">Verdadeiro quando a fase abre a janela em que o candidato pede isenção da taxa — exclusiva da fase de solicitação de isenção e incompatível com a coleta de inscrição.</param>
/// <param name="OrganizadaEmChamadas">Verdadeiro quando a fase se repete em chamadas, cada uma com os seus convocados — o edital passa a exigir ao menos um formulário obrigatório nela.</param>
public sealed record SinalizadoresDaFase(
    bool AgrupaEtapas,
    bool PermitePedidoDeReenvio,
    bool ColetaInscricao,
    bool ColetaSolicitacaoIsencao,
    bool OrganizadaEmChamadas);
