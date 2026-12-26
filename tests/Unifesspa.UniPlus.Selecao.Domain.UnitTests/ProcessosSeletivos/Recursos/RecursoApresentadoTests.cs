namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Recursos;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Xunit;

/// <summary>O recurso apresentado: prazo, decisões contestadas, versões e código de verificação (UNI-REQ-0272).</summary>
public sealed class RecursoApresentadoTests
{
    private const string Numero = "2027000123";
    private static readonly DateTimeOffset PublicadoEm = new(2027, 1, 25, 14, 0, 0, TimeSpan.FromHours(-3));
    private static readonly DateTimeOffset Fim = PublicadoEm.AddHours(48);
    private static readonly DecisaoContestada DaFase = Decisao(AlvoDoProcedimentoDeRecurso.DaArea("REDACAO"));
    private static readonly DecisaoContestada OutraArea = Decisao(AlvoDoProcedimentoDeRecurso.DaArea("MATEMATICA"));
    private static readonly DecisaoContestada DaEtapa = DecisaoContestada.Criar(
        LugarDaDecisao.DaEtapa(Guid.CreateVersion7()), TipoMotivoDeDecisao.NotaDaEtapa,
        AlvoDoProcedimentoDeRecurso.DoItem(Guid.CreateVersion7()), Guid.CreateVersion7());

    private readonly PrazoDeRecurso _prazo = Prazo();

    [Fact(DisplayName = "O recurso apresentado guarda a inscrição, o comprovante, o prazo e a primeira versão")]
    public void Apresentar_NoPrazo_GuardaAPrimeiraVersao()
    {
        InscricaoDoRecurso inscricao = new(Guid.CreateVersion7(), Numero, Guid.CreateVersion7());

        RecursoApresentado recurso = RecursoApresentado.Apresentar(_prazo, inscricao, Envio("Peço nova correção.", DaFase, DaEtapa), PublicadoEm).Value!;

        (recurso.ProcessoSeletivoId, recurso.PrazoDeRecursoId).Should().Be((_prazo.ProcessoSeletivoId, _prazo.Id));
        (recurso.InscricaoId, recurso.ComprovanteInscricaoId).Should().Be((inscricao.Id, inscricao.ComprovanteId));
        recurso.Versoes.Should().ContainSingle().Which.Numero.Should().Be(1);
        recurso.ApresentadoEm.Offset.Should().Be(TimeSpan.Zero);
        recurso.Decisoes.Should().OnlyContain(d => d.VersaoEmQueEntrou == 1 && d.RecursoId == recurso.Id && d.InscricaoId == inscricao.Id);
        recurso.DecisoesNaVersao(1).Should().BeEquivalentTo([DaFase, DaEtapa]);
    }

    [Fact(DisplayName = "Criar o recurso que seria recusado lança exceção em vez de devolver a recusa")]
    public void Criar_RecursoInvalido_LancaExcecao()
    {
        InscricaoDoRecurso inscricao = new(Guid.CreateVersion7(), Numero, Guid.CreateVersion7());

        FluentActions.Invoking(() => RecursoApresentado.Criar(_prazo, inscricao, Envio("Texto"), PublicadoEm)).Should().Throw<ArgumentException>();
        RecursoApresentado.Criar(_prazo, inscricao, Envio("Texto", DaFase), PublicadoEm).Versoes.Should().ContainSingle();
    }

    [Theory(DisplayName = "O recurso é aceito da publicação até antes do fim do prazo")]
    [InlineData(-1, false)]
    [InlineData(0, true)]
    [InlineData(172799, true)]
    [InlineData(172800, false)]
    public void Apresentar_LimitesDoPrazo(int segundosDesdeAPublicacao, bool aceito)
    {
        Result<RecursoApresentado> resultado = Apresentar(Envio("Texto", DaFase), PublicadoEm.AddSeconds(segundosDesdeAPublicacao));

        resultado.IsSuccess.Should().Be(aceito);
        Codigos(resultado).Should().Equal(aceito ? [] : [RecursoErrorCodes.ForaDoPrazo]);
    }

    [Fact(DisplayName = "Sem decisão contestada ou com decisão repetida, o recurso é recusado")]
    public void Apresentar_DecisoesInvalidas_Recusa()
    {
        Codigos(Apresentar(Envio("Texto"), PublicadoEm)).Should().Equal(RecursoErrorCodes.SemDecisaoContestada);

        Result<RecursoApresentado> repetida = Apresentar(Envio("Texto", DaFase, DaEtapa, DaFase), PublicadoEm);
        Codigos(repetida).Should().Equal(RecursoErrorCodes.DecisaoRepetida);
        repetida.Errors.Single().Field.Should().Be("decisoes[2]");
    }

    [Fact(DisplayName = "A nova apresentação com o mesmo conteúdo devolve a versão gravada; com outro, é recusada")]
    public void ApresentarDeNovo_ComparaOConteudo()
    {
        RecursoApresentado recurso = Apresentar(Envio("Texto", DaFase, DaEtapa), PublicadoEm).Value!;

        recurso.ApresentarDeNovo(Envio("Texto", DaEtapa, DaFase)).Value.Should().BeSameAs(recurso.VersaoAtual);
        recurso.ApresentarDeNovo(Envio("Outro texto", DaFase, DaEtapa)).Error!.Code.Should().Be(RecursoErrorCodes.JaApresentado);
        recurso.ApresentarDeNovo(Envio("Texto", DaFase)).Error!.Code.Should().Be(RecursoErrorCodes.JaApresentado);
        recurso.Versoes.Should().ContainSingle();
    }

    [Fact(DisplayName = "A alteração cria outra versão, acrescenta decisão e conserva a versão anterior")]
    public void Alterar_AcrescentaVersaoEDecisao()
    {
        RecursoApresentado recurso = Apresentar(Envio("Texto", DaFase), PublicadoEm).Value!;
        VersaoDoRecurso primeira = recurso.VersaoAtual;

        VersaoDoRecurso segunda = recurso.Alterar(_prazo, Numero, Envio("Texto novo", DaFase, OutraArea), PublicadoEm.AddHours(1)).Value!;

        segunda.Numero.Should().Be(2);
        recurso.VersaoAtual.Should().BeSameAs(segunda);
        recurso.DecisoesNaVersao(1).Should().Equal(DaFase);
        recurso.DecisoesNaVersao(2).Should().Equal(DaFase, OutraArea);
        recurso.IntegridadeConfere(primeira, Numero).Should().BeTrue();
        recurso.IntegridadeConfere(segunda, Numero).Should().BeTrue();
    }

    [Fact(DisplayName = "A alteração não retira decisão já contestada")]
    public void Alterar_RetirandoDecisao_Recusa()
    {
        RecursoApresentado recurso = Apresentar(Envio("Texto", DaFase, DaEtapa), PublicadoEm).Value!;

        Codigos(recurso.Alterar(_prazo, Numero, Envio("Texto", DaFase), PublicadoEm)).Should().Equal(RecursoErrorCodes.DecisaoRetirada);
        recurso.Versoes.Should().ContainSingle();
    }

    [Fact(DisplayName = "Depois do prazo, só o reenvio do mesmo conteúdo é respondido, com a versão já gravada")]
    public void Alterar_DepoisDoPrazo_SoDevolveOMesmoConteudo()
    {
        RecursoApresentado recurso = Apresentar(Envio("Texto", DaFase), PublicadoEm).Value!;

        recurso.Alterar(_prazo, Numero, Envio("Texto", DaFase), Fim).Value.Should().BeSameAs(recurso.VersaoAtual);
        Codigos(recurso.Alterar(_prazo, Numero, Envio("Outro", DaFase), Fim)).Should().Equal(RecursoErrorCodes.ForaDoPrazo);
    }

    [Fact(DisplayName = "Quem altera a partir de uma versão que não é a última precisa recarregar")]
    public void RecusaDaPrecondicao_VersaoAntigaOuSemMarca_Recusa()
    {
        RecursoApresentado recurso = Apresentar(Envio("Texto", DaFase), PublicadoEm).Value!;
        PrecondicaoIfMatch daPrimeira = PrecondicaoIfMatch.DeTags([recurso.VersaoAtual.ETag]);
        recurso.RecusaDaPrecondicao(daPrimeira).Should().BeNull();
        recurso.Alterar(_prazo, Numero, Envio("Segundo", DaFase), PublicadoEm).IsSuccess.Should().BeTrue();

        recurso.RecusaDaPrecondicao(daPrimeira)!.Code.Should().Be(RecursoErrorCodes.PrecondicaoFalhou);
        recurso.RecusaDaPrecondicao(PrecondicaoIfMatch.Ausente)!.Code.Should().Be(RecursoErrorCodes.PrecondicaoRequerida);
    }

    [Fact(DisplayName = "O prazo de outro resultado é erro de programação")]
    public void Alterar_ComOutroPrazo_Lanca()
    {
        RecursoApresentado recurso = Apresentar(Envio("Texto", DaFase), PublicadoEm).Value!;

        FluentActions.Invoking(() => recurso.Alterar(Prazo(), Numero, Envio("Outro", DaFase), PublicadoEm))
            .Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact(DisplayName = "O código de verificação cobre a inscrição e os códigos respondidos, nunca os valores")]
    public void IntegridadeConfere_NaoCobreOsValores()
    {
        RecursoApresentado recurso = Apresentar(Envio("Texto", DaFase), PublicadoEm).Value!;
        VersaoDoRecurso versao = recurso.VersaoAtual;

        recurso.IntegridadeConfere(versao, "2027000999").Should().BeFalse();
        versao.Restaurar(Conteudo("Outro texto"));
        recurso.IntegridadeConfere(versao, Numero).Should().BeTrue();
        versao.Restaurar(ConteudoDoRecurso.Criar(new Dictionary<string, JsonElement>(StringComparer.Ordinal), SemGrupos(), []));
        recurso.IntegridadeConfere(versao, Numero).Should().BeFalse();
    }

    [Fact(DisplayName = "O código de verificação cobre cada dado do documento e a ausência do SHA-256")]
    public void IntegridadeConfere_CobreOsDocumentos()
    {
        DocumentoNoRecurso enviado = new(Guid.CreateVersion7(), Guid.CreateVersion7(), OcorrenciaId: null, "Laudo", HashSha256: null);
        RecursoApresentado recurso = Apresentar(ComDocumentos(enviado), PublicadoEm).Value!;
        DocumentoNoRecurso[] outros =
        [
            enviado with { ArquivoId = Guid.CreateVersion7() },
            enviado with { ExigenciaId = Guid.CreateVersion7() },
            enviado with { OcorrenciaId = "membro-1" },
            enviado with { NomeDoDocumento = "Outro" },
            enviado with { HashSha256 = new string('a', 64) },
        ];

        recurso.IntegridadeConfere(recurso.VersaoAtual, Numero).Should().BeTrue();
        outros.Should().OnlyContain(outro => !ConfereCom(recurso, outro));
    }

    [Fact(DisplayName = "O mesmo arquivo é o mesmo conteúdo, com ou sem o SHA-256 e em qualquer ordem; outro arquivo é outro conteúdo")]
    public void ApresentarDeNovo_ComparaOsDocumentosPeloArquivo()
    {
        DocumentoNoRecurso laudo = new(Guid.CreateVersion7(), Guid.CreateVersion7(), OcorrenciaId: null, "Laudo", HashSha256: null);
        DocumentoNoRecurso complementar = laudo with { ArquivoId = Guid.CreateVersion7(), NomeDoDocumento = "Documento complementar" };
        RecursoApresentado recurso = Apresentar(ComDocumentos(laudo, complementar), PublicadoEm).Value!;
        EnvioDoRecurso repetido = ComDocumentos(complementar, laudo with { HashSha256 = new string('a', 64) });

        recurso.JaTem(repetido).Should().BeTrue();
        repetido.Conteudo.GetHashCode().Should().Be(ComDocumentos(laudo, complementar).Conteudo.GetHashCode());
        recurso.JaTem(ComDocumentos(laudo)).Should().BeFalse();
        recurso.JaTem(ComDocumentos(laudo, laudo with { ArquivoId = Guid.CreateVersion7() })).Should().BeFalse();
    }

    [Fact(DisplayName = "O texto do conteúdo não mostra o que a pessoa escreveu")]
    public void Conteudo_ToString_NaoMostraOTexto() =>
        Envio("Justificativa com dado de saúde", DaFase).ToString().Should().NotContain("saúde");

    [Fact(DisplayName = "As decisões fora das contestáveis são apontadas pela posição")]
    public void DasNaoContestaveis_ApontaAPosicao()
    {
        FieldError recusa = RecusasDoRecursoApresentado.DasNaoContestaveis([DaFase, DaEtapa], [DaFase]).Should().ContainSingle().Which;

        (recusa.Field, recusa.Error.Code).Should().Be(("decisoes[1]", RecursoErrorCodes.DecisaoNaoContestavel));
    }

    private Result<RecursoApresentado> Apresentar(EnvioDoRecurso envio, DateTimeOffset agora) =>
        RecursoApresentado.Apresentar(_prazo, new(Guid.CreateVersion7(), Numero, Guid.CreateVersion7()), envio, agora);

    private static IEnumerable<string> Codigos<T>(Result<T> resultado) => resultado.Errors.Select(static erro => erro.Error.Code);

    private static EnvioDoRecurso Envio(string justificativa, params DecisaoContestada[] decisoes) => new(decisoes, Conteudo(justificativa));

    private static EnvioDoRecurso ComDocumentos(params DocumentoNoRecurso[] documentos) => new([DaFase], Conteudo("Texto").ComDocumentos(documentos));

    private static bool ConfereCom(RecursoApresentado recurso, DocumentoNoRecurso documento)
    {
        recurso.VersaoAtual.Restaurar(Conteudo("Texto").ComDocumentos([documento]));
        return recurso.IntegridadeConfere(recurso.VersaoAtual, Numero);
    }

    private static ConteudoDoRecurso Conteudo(string justificativa) => ConteudoDoRecurso.Criar(
        new Dictionary<string, JsonElement>(StringComparer.Ordinal) { ["JUSTIFICATIVA"] = JsonSerializer.SerializeToElement(justificativa) }, SemGrupos(), []);

    private static Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> SemGrupos() => new(StringComparer.Ordinal);

    private static DecisaoContestada Decisao(AlvoDoProcedimentoDeRecurso alvo) =>
        DecisaoContestada.Criar(LugarDaDecisao.DaFase(Guid.CreateVersion7()), TipoMotivoDeDecisao.Classificacao, alvo, null);

    private static PrazoDeRecurso Prazo()
    {
        AtoDoProcesso ato = AtoDoProcesso.Registrar(
            new NovoAtoDoProcesso(
                Guid.CreateVersion7(), Guid.CreateVersion7(), "RESULTADO", "Resultado", "5/2027", new DateOnly(2027, 1, 25), "Diretor do CEPS", "ceps",
                "psm-medicina-2027", Guid.CreateVersion7(), [], AtoCorrigidoId: null, MotivoDaCorrecao: null),
            PublicadoEm).Value!;
        return PrazoDeRecurso.Abrir(ato, Guid.CreateVersion7(), new(PublicadoEm, PublicadoEm, Fim));
    }
}
