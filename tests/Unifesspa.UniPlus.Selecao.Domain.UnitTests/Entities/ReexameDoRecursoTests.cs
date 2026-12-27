namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Recursos.Julgamento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ReexameDoRecursoTests
{
    private static readonly DateTimeOffset FimDoPrazo = new(2027, 2, 17, 3, 0, 0, TimeSpan.Zero);
    private static readonly Guid Exigencia = Guid.CreateVersion7();
    private static readonly Guid Banca = Guid.CreateVersion7();
    private static readonly Guid Versao = Guid.CreateVersion7();

    [Fact(DisplayName = "O reexame só existe a partir do fim do prazo do recurso")]
    public void PrazoEncerrado_APartirDoFimExclusivo()
    {
        PrazoDeRecurso prazo = PrazoDeRecursoTests.PrazoAberto();

        ReexameDoRecurso.PrazoEncerrado(prazo.FimExclusivo.AddTicks(-1)).Compile()(prazo).Should().BeFalse();
        ReexameDoRecurso.PrazoEncerrado(prazo.FimExclusivo).Compile()(prazo).Should().BeTrue();
    }

    [Fact(DisplayName = "Cada documento tem a situação dos arquivos dele, e o que só tem arquivo recusado não se reexamina")]
    public void Documentos_SituacaoPorDocumento()
    {
        ReexameDoRecurso reexame = Reexame(
            Verificado("1"), Verificado("2"), EmVerificacao("2"), Recusado("3"), Recusado("4"), Verificado("4"), Verificado("5"));

        IReadOnlyList<DocumentoDoReexame> documentos = reexame.Documentos([Conclusao("5")]);

        documentos.Select(static d => (d.Documento.OcorrenciaId, d.Situacao, d.Verificados.Count)).Should().BeEquivalentTo(new[]
        {
            ("1", SituacaoDoDocumentoNoReexame.Pendente, 1),
            ("2", SituacaoDoDocumentoNoReexame.AguardandoVerificacao, 1),
            ("3", SituacaoDoDocumentoNoReexame.NaoReexaminado, 0),
            ("4", SituacaoDoDocumentoNoReexame.Pendente, 1),
            ("5", SituacaoDoDocumentoNoReexame.Concluido, 1),
        });
    }

    [Fact(DisplayName = "Com o mesmo documento de duas pessoas, cada uma recebe a própria conclusão, uma aceita e a outra não")]
    public void Conferir_MesmoDocumentoDeDuasPessoas_ConcluiCadaUmaPorSi()
    {
        ItemDaAnalise mae = ItemDaPessoa("mae");
        ItemDaAnalise pai = ItemDaPessoa("pai");
        MotivoDoParecer ilegivel = new(Guid.CreateVersion7(), SentidoDoMotivo.Desfavoravel);

        Result<IReadOnlyList<DecisaoConferida>> resultado = ConferenciaDoReexame.Conferir(
        [
            new(mae.ItemId, "ACEITO", null, null, null, null, null),
            new(pai.ItemId, "NAO_ACEITO", ilegivel.Id, "O contracheque segue ilegível.", ["9.14"], null, null),
        ], [mae, pai], [], [], [ilegivel]);

        resultado.Errors.Should().BeEmpty();
        resultado.Value!.Select(static d => (d.Item.OcorrenciaId, d.Resultado)).Should().Equal(
            ("mae", ResultadoDoItemDoParecer.Aceito), ("pai", ResultadoDoItemDoParecer.NaoAceito));
    }

    [Fact(DisplayName = "A conclusão do documento de uma pessoa não conclui o mesmo documento da outra")]
    public void Documentos_ConclusaoDeUmaPessoa_DeixaADaOutraPendente()
    {
        ReexameDoRecurso reexame = Reexame(Verificado("mae"), Verificado("pai"));

        IReadOnlyList<DocumentoDoReexame> documentos = reexame.Documentos([Conclusao("mae")]);

        documentos.Select(static d => (d.Documento.OcorrenciaId, d.Situacao)).Should().BeEquivalentTo(new[]
        {
            ("mae", SituacaoDoDocumentoNoReexame.Concluido),
            ("pai", SituacaoDoDocumentoNoReexame.Pendente),
        });
    }

    [Fact(DisplayName = "Fica por concluir o documento pendente ou em verificação; o recusado, o não recebido e o concluído não")]
    public void PorConcluir_SoOPendenteEOEmVerificacao()
    {
        ReexameDoRecurso reexame = Reexame(
            Verificado("1"), EmVerificacao("2"), Recusado("3"), NaoRecebido("4"), Verificado("5"));

        IReadOnlyList<DocumentoDoReexame> documentos = reexame.Documentos([Conclusao("5")]);

        documentos.Where(static d => d.PorConcluir).Select(static d => d.Documento.OcorrenciaId).Should().BeEquivalentTo("1", "2");
    }

    [Fact(DisplayName = "A conclusão de uma banca não conclui o mesmo documento reenviado para outra")]
    public void Documentos_ConclusaoDeUmaBanca_DeixaODaOutraPendente()
    {
        ArquivoReenviado daBanca = Verificado("mae");
        ArquivoDaApresentacao doOutro = Verificado("mae").Arquivo;
        DocumentoNoRecurso anexo = new(doOutro.Id, Exigencia, "mae", "Comprovante de renda", HashSha256: null);
        Guid outraBanca = Guid.CreateVersion7();
        ReexameDoRecurso reexame = Reexame(
            daBanca, new(DocumentoReenviadoNoRecurso.De(Versao, anexo, Guid.CreateVersion7(), outraBanca), doOutro));

        IReadOnlyList<DocumentoDoReexame> documentos = reexame.Documentos([Conclusao("mae")]);

        documentos.Select(static d => (d.Documento.BancaId, d.PorConcluir)).Should().BeEquivalentTo(new[]
        {
            (Banca, false),
            (outraBanca, true),
        });
    }

    [Fact(DisplayName = "O julgamento é recusado enquanto o reexame não termina e segue depois dele, também quando a banca é a mesma")]
    public void Julgamento_SoDepoisDoReexame()
    {
        JulgamentoDeTeste teste = new();
        ReexameDoRecurso reexame = Reexame(Verificado("mae"));
        teste.DocumentosPorConcluir = reexame.Documentos([]).Count(static d => d.PorConcluir);

        teste.RegistrarProposta(dia: 2).Errors.Select(static erro => erro.Error.Code)
            .Should().Equal(JulgamentoDeRecursoErrorCodes.ReexamePendente);

        teste.DocumentosPorConcluir = reexame.Documentos([Conclusao("mae")]).Count(static d => d.PorConcluir);

        teste.RegistrarProposta(dia: 2).IsSuccess.Should().BeTrue();
    }

    private static ItemDaAnalise ItemDaPessoa(string pessoa) =>
        new(Guid.CreateVersion7(), Exigencia, pessoa, Apresentado: false, PedeDataDeEmissao: false, PedeDataDeVencimento: false);

    [Fact(DisplayName = "No reexame o documento tem o arquivo do recurso, e o aceite pede a data mesmo se nada foi entregue antes")]
    public void Conferir_AceiteDeDocumentoNaoEntregueAntes_PedeAData()
    {
        ItemDaAnalise item = new(Guid.CreateVersion7(), Exigencia, null, Apresentado: false, PedeDataDeEmissao: false, PedeDataDeVencimento: true);
        DecisaoInformada aceite = new(item.ItemId, "ACEITO", null, null, null, null, null);

        Result<IReadOnlyList<DecisaoConferida>> resultado = ConferenciaDoReexame.Conferir([aceite], [item], [], [], []);

        resultado.Errors.Should().ContainSingle().Which.Field.Should().Be("itens[0].dataDeVencimento");
        ConferenciaDoReexame.Conferir([aceite with { DataDeVencimento = new DateOnly(2030, 1, 1) }], [item], [], [], []).IsSuccess.Should().BeTrue();
    }

    [Fact(DisplayName = "O documento por concluir que a leitura não oferece para decidir recusa a conclusão, ainda que o pedido venha vazio")]
    public void Conferir_DocumentoForaDaLeitura_RecusaPorFaltaDeAcesso()
    {
        Guid item = Guid.CreateVersion7();

        Result<IReadOnlyList<DecisaoConferida>> resultado = ConferenciaDoReexame.Conferir([], [], [item], [item], []);

        resultado.Errors.Should().ContainSingle().Which.Error.Code.Should().Be(ParecerDaBancaErrors.ItemSemAcesso().Code);
    }

    [Theory(DisplayName = "O arquivo retirado só conta para o reexame quando passou pela verificação")]
    [InlineData(true)]
    [InlineData(false)]
    public void SemRecusa_ArquivoRetirado_SoContaOVerificado(bool verificado)
    {
        ArquivoDaApresentacao arquivo = (verificado ? Verificado("1") : NaoRecebido("1")).Arquivo;
        arquivo.Retirar(ArquivoDaApresentacaoTests.DocumentoDaPessoa());

        ArquivoReenviado.SemRecusa.Compile()(arquivo).Should().Be(verificado);
    }

    [Fact(DisplayName = "O arquivo cujo envio não se completou aparece como não recebido, e não como recusado")]
    public void Situacao_ArquivoNaoRecebido_NaoEhRecusado()
    {
        NaoRecebido("1").Situacao.Should().Be(SituacaoDoArquivoNoReexame.NaoRecebido);
        Recusado("2").Situacao.Should().Be(SituacaoDoArquivoNoReexame.Recusado);
    }

    [Fact(DisplayName = "Quando a verificação termina, só o que faltava fica por concluir, e o já concluído segue concluído")]
    public void Documentos_VerificacaoTerminaDepoisDaConclusao_SoOQueFaltavaFicaPendente()
    {
        ArquivoReenviado esperando = EmVerificacao("2");
        ReexameDoRecurso reexame = Reexame(Verificado("1"), esperando);
        ReexameDeDocumento primeira = Conclusao("1");

        reexame.Documentos([primeira]).Select(static documento => documento.Situacao).Should()
            .Equal(SituacaoDoDocumentoNoReexame.Concluido, SituacaoDoDocumentoNoReexame.AguardandoVerificacao);

        esperando.Arquivo.RegistrarVerificado(1024, new string('a', 64), FormatoPermitido.Pdf).Should().BeTrue();

        reexame.Documentos([primeira]).Select(static documento => documento.Situacao).Should()
            .Equal(SituacaoDoDocumentoNoReexame.Concluido, SituacaoDoDocumentoNoReexame.Pendente);
    }

    private static ReexameDoRecurso Reexame(params ArquivoReenviado[] arquivos) =>
        new(Guid.CreateVersion7(), FimDoPrazo, new(CadastroConcluidoDeTeste.AvaliacaoLivre(), null!), arquivos) { PrazoDeRecursoId = Guid.CreateVersion7() };

    private static ArquivoReenviado Verificado(string pessoa)
    {
        ArquivoReenviado arquivo = EmVerificacao(pessoa);
        arquivo.Arquivo.RegistrarVerificado(1024, new string('a', 64), FormatoPermitido.Pdf).Should().BeTrue();
        return arquivo;
    }

    private static ArquivoReenviado NaoRecebido(string pessoa)
    {
        ArquivoReenviado arquivo = EmVerificacao(pessoa);
        arquivo.Arquivo.PedirReenvio().Should().BeTrue();
        return arquivo;
    }

    private static ArquivoReenviado Recusado(string pessoa)
    {
        ArquivoReenviado arquivo = EmVerificacao(pessoa);
        arquivo.Arquivo.RegistrarRecusa(MotivoDeRecusaDoArquivo.PdfComSenha).Should().BeTrue();
        return arquivo;
    }

    private static ArquivoReenviado EmVerificacao(string pessoa)
    {
        ArquivoDaApresentacao arquivo = ArquivoDaApresentacaoTests.EmVerificacao();
        DocumentoNoRecurso anexo = new(arquivo.Id, Exigencia, pessoa, "Comprovante de renda", HashSha256: null);
        return new(DocumentoReenviadoNoRecurso.De(Versao, anexo, Guid.CreateVersion7(), Banca), arquivo);
    }

    private static ReexameDeDocumento Conclusao(string pessoa) => ReexameDeDocumento.Concluir(
        EmVerificacao(pessoa).Documento, Guid.CreateVersion7(), new PessoaDaBanca("emissor-de-teste", "avaliadora"), Guid.CreateVersion7(),
        ConteudoCifradoDoParecer.Reidratar([1]), FimDoPrazo);
}
