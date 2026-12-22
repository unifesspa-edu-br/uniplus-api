namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.PassosDoEnvelopeFechado;

/// <summary>
/// A cadeia completa do envelope fechado: um processo RICO,
/// publicado pelo caminho HTTP com todas as dimensões do envelope, o ato confirmado em Publicações — não só enfileirado —, a retificação pelo envio
/// único, o segundo ato confirmado retificando o primeiro, e a versão vigente refletindo a
/// retificação.
/// </summary>
/// <remarks>
/// <para>
/// Nenhum cenário isolado aqui é novo: cada elo já tem dono
/// (<c>RegistroDeAtoPorFilaDuravelTests</c>, <c>CicloDaRetificacaoEndpointTests</c>,
/// <c>EnvelopeCodecRoundTripTests</c>, <c>PoliticaDeOrdenacaoTests</c>). O que não existia em teste
/// algum era a <b>corrente inteira</b>, pelo caminho HTTP, com um processo que exercita dados
/// coletados, ordem de remanejamento, divulgação e formulário — o exemplo rico só era exercitado
/// por chamada direta ao domínio (<c>ExemploDeProcessoSeletivo</c>), nunca publicado por HTTP.
/// </para>
/// <para>
/// A golden fixture de <c>ExemploDeProcessoSeletivo</c> <b>não é oráculo</b> deste teste: a API de cronograma
/// resolve <c>TipoFaseId</c>/<c>TiposBancaIds</c> contra o catálogo vivo de Configuração, e o
/// envelope produzido por HTTP é semanticamente equivalente ao do exemplo de domínio, não idêntico
/// byte a byte. Os catálogos que os handlers resolvem (tipos de fase, tipos de banca, ofertas de
/// curso, referência de reserva demográfica, unidade administradora) não têm <c>HasData</c> — são
/// semeados aqui, diretamente pelo <c>DbContext</c> de cada módulo, sob o mesmo Postgres
/// compartilhado que a <see cref="CascadingFixture"/> já provisiona para o host inteiro. Falta de
/// seed de catálogo é falha de arranjo, nunca evidência de endpoint ausente.
/// </para>
/// </remarks>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
[Trait("Category", "OutboxCapability")]
[Trait("Category", "OutboxCascading")]
public sealed class EnvelopeFechadoE2ETests
{
    private const string TituloDoCiclo =
        "Ciclo completo pelo HTTP: criar → configurar todas as dimensões → GET /conformidade verde → " +
        "publicar (ato V1 confirmado em Publicações) → abrir/alterar/fechar retificação (ato V2 confirmado, " +
        "retificando V1) → GET /snapshot-vigente reflete V2, V1 permanece intacta";

    private readonly CascadingFixture _fixture;

    public EnvelopeFechadoE2ETests(CascadingFixture fixture) => _fixture = fixture;

    [Fact(DisplayName = TituloDoCiclo)]
    public async Task CicloCompleto_DoHttpAoAtoConfirmadoEmPublicacoes()
    {
        Cenario cenario = await PrepararAsync(_fixture.Factory);

        await ConfigurarTodasAsDimensoesAsync(cenario);
        await RecursoDoResultadoPeloEndpointDeTeste.DeclararRecursoDoResultadoAsync(cenario);
        await ConferirChecklistVerdeAsync(cenario);
        await PublicarEConfirmarV1Async(cenario);
        await RetificarPeloEnvioUnicoAsync(cenario);
        await ConferirIdentidadeEAtoV2Async(cenario);
        await ConferirSnapshotVigenteAsync(cenario);
    }
}
