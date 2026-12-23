namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>A que envio pertence cada documento, com duas convocações da mesma inscrição para o mesmo formulário.</summary>
public sealed class DocumentosNoEnvioDaConvocacaoTests
{
    private const string Habilitacao = "HABILITACAO";

    private static readonly RelogioFixo Relogio = new(new DateTimeOffset(2026, 2, 3, 12, 0, 0, TimeSpan.Zero));
    private static readonly HashSet<Guid> Nenhum = [];

    private readonly Guid _inscricao = Guid.CreateVersion7();
    private readonly Guid _primeira = Guid.CreateVersion7();
    private readonly Guid _segunda = Guid.CreateVersion7();
    private readonly DocumentoExigido _laudo = DocumentoExigidoDeTeste.Novo().ComTipo("LAUDO", "Laudo", "PESSOAL").Criar().Value!;
    private readonly DocumentoExigido _renda = DocumentoExigidoDeTeste.Novo().ComTipo("RENDA", "Comprovante de renda", "PESSOAL").Criar().Value!;

    [Fact(DisplayName = "O documento anexado no rascunho da segunda convocação passa à primeira, que envia antes")]
    public void SegundaAnexaEPrimeiraEnvia_DocumentoPassaAPrimeira()
    {
        ApresentacaoDeDocumento proprio = Documento(_primeira, _laudo);
        ApresentacaoDeDocumento daSegunda = Documento(_segunda, _renda);

        DocumentosNoEnvioDaConvocacao.QuePassamAoEnvio([proprio, daSegunda], _primeira, Nenhum, Nenhum).Should().Equal(daSegunda.Id);
    }

    [Fact(DisplayName = "O arquivo que a segunda convocação iniciou e ainda não foi verificado fica para o envio seguinte da primeira")]
    public void ArquivoPendenteDaSegunda_PrimeiraEnvia_FicaParaOEnvioSeguinte()
    {
        ApresentacaoDeDocumento daSegunda = Documento(_segunda, _laudo);
        ArquivoDaApresentacao pendente = Arquivo(DocumentoDoArquivo.DoPreenchimento(daSegunda.Id));
        ArquivoDaApresentacao emVerificacao = Confirmado(DocumentoDoArquivo.DoPreenchimento(daSegunda.Id));
        ArquivoDaApresentacao verificado = Verificado(DocumentoDoArquivo.DoPreenchimento(daSegunda.Id));
        ArquivoDaApresentacao deOutroFormulario = Arquivo(DocumentoDoArquivo.DoPreenchimento(Guid.CreateVersion7()));

        DocumentosNoEnvioDaConvocacao.QueFicamParaOEnvioSeguinte([daSegunda], [pendente, emVerificacao, verificado, deOutroFormulario])
            .Should().Equal(pendente, emVerificacao);
    }

    [Fact(DisplayName = "O arquivo que fica para o envio seguinte sai do documento vigente e entra na correção pendente")]
    public void ArquivoPendente_PassaACorrecaoPendente()
    {
        ApresentacaoDeDocumento documento = Documento(_segunda, _laudo);
        ArquivoDaApresentacao arquivo = Arquivo(DocumentoDoArquivo.DoPreenchimento(documento.Id));
        ApresentacaoDaCorrecaoPendente emCorrecao = ApresentacaoDaCorrecaoPendente.CriarDoDocumento(Guid.CreateVersion7(), documento);

        arquivo.PassarACorrecao(emCorrecao);

        (emCorrecao.ExigenciaId, emCorrecao.MembroId, emCorrecao.NomeDoDocumento).Should().Be((_laudo.Id, documento.MembroId, "Laudo"));
        (arquivo.ApresentacaoId, arquivo.ApresentacaoDaCorrecaoPendenteId).Should().Be(((Guid?)null, (Guid?)emCorrecao.Id));
    }

    [Fact(DisplayName = "A segunda convocação que envia sem alterar arquivo deixa o documento com a primeira")]
    public void SegundaEnviaSemAlterar_DocumentoFicaComAPrimeira() =>
        DocumentosNoEnvioDaConvocacao.QuePassamAoEnvio([Documento(_primeira, _laudo)], _segunda, new HashSet<Guid> { _primeira }, Nenhum)
            .Should().BeEmpty();

    [Fact(DisplayName = "O documento de um envio anterior passa ao envio que o alterou")]
    public void SegundaEnviaAlterando_DocumentoPassaASegunda()
    {
        ApresentacaoDeDocumento alterado = Documento(_primeira, _laudo);
        ApresentacaoDeDocumento intacto = Documento(_primeira, _renda);

        DocumentosNoEnvioDaConvocacao.QuePassamAoEnvio([alterado, intacto], _segunda, new HashSet<Guid> { _primeira }, new HashSet<Guid> { alterado.Id })
            .Should().Equal(alterado.Id);
    }

    [Fact(DisplayName = "Altera o documento quem retira um arquivo dele ou acrescenta um arquivo aceito, não quem deixa um pendente")]
    public void AlteradosPelaCorrecao_RetiradaEAcrescimoAceito()
    {
        ApresentacaoDeDocumento comRetirada = Documento(_primeira, _laudo);
        ApresentacaoDeDocumento comAcrescimo = Documento(_primeira, _renda);
        ArquivoDaApresentacao retirado = Verificado(DocumentoDoArquivo.DoPreenchimento(comRetirada.Id));
        (CorrecoesDaInscricao correcoes, CorrecaoPendente correcao) = Correcao(retirado.Id);
        ApresentacaoDaCorrecaoPendente emCorrecao = ApresentacaoDaCorrecaoPendente.Criar(correcao.Id, _renda, null);
        ArquivoDaApresentacao acrescentado = Verificado(DocumentoDoArquivo.DaCorrecaoPendente(emCorrecao.Id));

        IReadOnlySet<Guid> Alterados(HashSet<Guid> aceitos) => DocumentosNoEnvioDaConvocacao.AlteradosPelaCorrecao(
            [comRetirada, comAcrescimo], [retirado, acrescentado], correcoes, [emCorrecao], aceitos);

        Alterados([acrescentado.Id]).Should().BeEquivalentTo([comRetirada.Id, comAcrescimo.Id]);
        Alterados([]).Should().Equal(comRetirada.Id);
    }

    private (CorrecoesDaInscricao Correcoes, CorrecaoPendente Correcao) Correcao(Guid retirado)
    {
        FormularioDaInscricao enviado = FormularioDaInscricao.Reidratar(Guid.CreateVersion7(),
            PreenchimentoDoCandidato.Criar(OpcoesDeCursoDaInscricao.Reidratar(null, null), new Dictionary<string, JsonElement>(),
                new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>(), []),
            new Dictionary<string, JsonElement>(), new Dictionary<string, DefinicaoDaResposta>(), FormulariosDasRespostas.Vazio);
        CorrecoesDaInscricao correcoes = new(_inscricao, new Dictionary<string, Guid> { [Habilitacao] = _segunda }, []);
        correcoes.MarcarRetirada(Habilitacao, retirado, enviado);
        return (correcoes, correcoes.Todas.Single());
    }

    private ApresentacaoDeDocumento Documento(Guid preenchimento, DocumentoExigido exigencia) =>
        ApresentacaoDeDocumento.Criar(_inscricao, preenchimento, exigencia, null, null).Value!;

    private ArquivoDaApresentacao Arquivo(DocumentoDoArquivo documento) => ArquivoDaApresentacao.IniciarPendente(
        documento, _inscricao, _laudo, "application/pdf", 2048, Relogio, TimeSpan.FromMinutes(15)).Value!;

    private ArquivoDaApresentacao Confirmado(DocumentoDoArquivo documento)
    {
        ArquivoDaApresentacao arquivo = Arquivo(documento);
        arquivo.Confirmar("\"etag-do-put\"", Relogio).IsSuccess.Should().BeTrue();
        return arquivo;
    }

    private ArquivoDaApresentacao Verificado(DocumentoDoArquivo documento)
    {
        ArquivoDaApresentacao arquivo = Confirmado(documento);
        arquivo.RegistrarVerificado(2048, new string('a', 64), FormatoPermitido.Pdf);
        return arquivo;
    }
}
