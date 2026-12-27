namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Assinantes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static ApoioDoDocumentoDoResultado;

public sealed class DocumentoDoResultadoTests
{
    [Fact(DisplayName = "O documento pedido nasce em geração, com o item, o cálculo, o resumo, a autoria e o prazo")]
    public void Pedir_DadosValidos_NasceEmGeracao()
    {
        DocumentoDoResultado documento = Pedido();

        (documento.ProcessoSeletivoId, documento.ItemDoEdital, documento.CicloDoItem).Should().Be((Processo, "resultado-preliminar", 2));
        (documento.CalculoId, documento.ChamadaId, documento.ResumoDosDados).Should().Be((Calculo, (Guid?)null, Resumo));
        (documento.Origem, documento.VersaoDoModelo).Should().Be((new CalculoDeOrigem(Calculo), VersaoDoModeloDoDocumento.DaClassificacao));
        (documento.PedidoPorConta, documento.PedidoPorNome).Should().Be(("conta-do-ceps", "Servidora de Teste"));
        (documento.PedidoEm, documento.PrazoAte).Should().Be((PedidoEm, PrazoAte));
        (documento.Situacao, documento.Falha, documento.GeradoEm).Should().Be((SituacaoDoDocumentoDoResultado.EmGeracao, null, null));
        documento.Arquivos.Should().BeEmpty();
    }

    [Fact(DisplayName = "Os instantes ficam na precisão do banco, e o nome de quem pediu pode faltar")]
    public void Pedir_InstanteComResto_TruncaEAceitaFaltaDoNome()
    {
        DocumentoDoResultado documento = DocumentoDoResultado.Pedir(
            Item(), DoCalculo(), Versao, Resumo, new("conta-do-ceps", null, PedidoEm.AddTicks(7)), PrazoAte.AddTicks(3), Assinantes);

        (documento.PedidoEm, documento.PrazoAte, documento.PedidoPorNome).Should().Be((PedidoEm, PrazoAte, null));
    }

    [Theory(DisplayName = "O resumo que não é um SHA-256 em hexadecimal minúsculo é recusado")]
    [InlineData("")]
    [InlineData("cccc")]
    [InlineData("CCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCC")]
    public void Pedir_ResumoInvalido_Recusa(string resumo) =>
        FluentActions.Invoking(() => DocumentoDoResultado.Pedir(Item(), DoCalculo(), Versao, resumo, Autoria(), PrazoAte, Assinantes)).Should().Throw<ArgumentException>();

    [Fact(DisplayName = "Cálculo ou versão vazios, pedido sem instante e prazo que não é posterior ao pedido são recusados")]
    public void Pedir_DadoAusenteOuPrazoVencido_Recusa()
    {
        FluentActions.Invoking(() => DocumentoDoResultado.Pedir(Item(), new CalculoDeOrigem(Guid.Empty), Versao, Resumo, Autoria(), PrazoAte, Assinantes)).Should().Throw<ArgumentException>();
        FluentActions.Invoking(() => DocumentoDoResultado.Pedir(Item(), DoCalculo(), Versao, Resumo, new("conta", null, default), PrazoAte, Assinantes))
            .Should().Throw<ArgumentException>();
        FluentActions.Invoking(() => DocumentoDoResultado.Pedir(Item(), DoCalculo(), Guid.Empty, Resumo, Autoria(), PrazoAte, Assinantes))
            .Should().Throw<ArgumentException>();
        FluentActions.Invoking(() => DocumentoDoResultado.Pedir(Item(), DoCalculo(), Versao, Resumo, Autoria(), PedidoEm, Assinantes)).Should().Throw<ArgumentException>();
    }

    [Fact(DisplayName = "O documento guarda a lista inteira: a conta e o nome de quem assina e, de quem ficou de fora, só a causa")]
    public void Pedir_ComALista_GravaCadaPosicao()
    {
        DocumentoDoResultado documento = Pedido();

        documento.VersaoConfiguracaoId.Should().Be(Versao);
        documento.Assinantes.Select(static a => (a.Posicao, a.CodigoDaConta, a.Nome, a.Causa)).Should().Equal(
            (1, "conta-ficticia-a", "Betina Fictícia", null),
            (2, null, null, CausaDoAssinantePulado.SemAutoridade),
            (3, "conta-ficticia-c", "Breno Fictício", null));
        documento.Assinantes.Should().OnlyContain(a => a.DocumentoDoResultadoId == documento.Id);
        documento.AssinantesAptos().Should().Equal(Assinantes.Aptos);
    }

    [Theory(DisplayName = "Em geração, a situação é falha a partir do prazo, sem mudar o que está gravado")]
    [InlineData(-1, SituacaoDoDocumentoDoResultado.EmGeracao)]
    [InlineData(0, SituacaoDoDocumentoDoResultado.Falhou)]
    [InlineData(1, SituacaoDoDocumentoDoResultado.Falhou)]
    public void SituacaoEm_EmGeracao_DependeDoPrazo(int segundosDepoisDoPrazo, SituacaoDoDocumentoDoResultado esperada)
    {
        DocumentoDoResultado documento = Pedido();

        documento.SituacaoEm(PrazoAte.AddSeconds(segundosDepoisDoPrazo)).Should().Be(esperada);

        (documento.Situacao, documento.Falha).Should().Be((SituacaoDoDocumentoDoResultado.EmGeracao, null));
    }

    [Theory(DisplayName = "A geração que passou do prazo sem terminar falhou por tempo esgotado, e só a falha tem motivo")]
    [InlineData(SituacaoDoDocumentoDoResultado.EmGeracao, -1, null)]
    [InlineData(SituacaoDoDocumentoDoResultado.EmGeracao, 0, FalhaNaGeracaoDoDocumento.TempoEsgotado)]
    [InlineData(SituacaoDoDocumentoDoResultado.Falhou, 1, FalhaNaGeracaoDoDocumento.ServicoIndisponivel)]
    [InlineData(SituacaoDoDocumentoDoResultado.Pronto, 1, null)]
    [InlineData(SituacaoDoDocumentoDoResultado.Descartado, 1, null)]
    [InlineData(SituacaoDoDocumentoDoResultado.Substituido, 1, null)]
    public void FalhaEm_CadaSituacao_DizOMotivoSoDaFalha(
        SituacaoDoDocumentoDoResultado situacao, int segundosDepoisDoPrazo, FalhaNaGeracaoDoDocumento? esperada) =>
        Na(situacao).FalhaEm(PrazoAte.AddSeconds(segundosDepoisDoPrazo)).Should().Be(esperada);

    [Theory(DisplayName = "Terminada a geração, o prazo vencido não muda a situação")]
    [InlineData(SituacaoDoDocumentoDoResultado.Pronto)]
    [InlineData(SituacaoDoDocumentoDoResultado.Falhou)]
    [InlineData(SituacaoDoDocumentoDoResultado.Descartado)]
    [InlineData(SituacaoDoDocumentoDoResultado.Substituido)]
    public void SituacaoEm_JaTerminada_FicaComoEsta(SituacaoDoDocumentoDoResultado situacao) =>
        Na(situacao).SituacaoEm(PrazoAte.AddDays(1)).Should().Be(situacao);

    [Theory(DisplayName = "A falha é gravada com o motivo, sem data de geração nem arquivo")]
    [InlineData(FalhaNaGeracaoDoDocumento.ServicoIndisponivel)]
    [InlineData(FalhaNaGeracaoDoDocumento.TempoEsgotado)]
    [InlineData(FalhaNaGeracaoDoDocumento.ArquivoNaoGerado)]
    public void Falhar_EmGeracao_GravaOMotivo(FalhaNaGeracaoDoDocumento falha)
    {
        DocumentoDoResultado documento = Pedido();

        documento.Falhar(falha).Should().BeTrue();

        (documento.Situacao, documento.Falha, documento.GeradoEm).Should().Be((SituacaoDoDocumentoDoResultado.Falhou, falha, null));
        documento.Arquivos.Should().BeEmpty();
    }

    [Fact(DisplayName = "A falha fora da lista é recusada")]
    public void Falhar_MotivoDesconhecido_Recusa() =>
        FluentActions.Invoking(() => Pedido().Falhar((FalhaNaGeracaoDoDocumento)99)).Should().Throw<ArgumentOutOfRangeException>();

    [Fact(DisplayName = "O descarte não grava falha, data de geração nem arquivo")]
    public void Descartar_EmGeracao_Descarta()
    {
        DocumentoDoResultado documento = Pedido();

        documento.Descartar().Should().BeTrue();

        (documento.Situacao, documento.Falha, documento.GeradoEm).Should().Be((SituacaoDoDocumentoDoResultado.Descartado, null, null));
        documento.Arquivos.Should().BeEmpty();
    }

    [Theory(DisplayName = "Depois de terminada, a geração não conclui, não falha nem é descartada, e nada muda")]
    [InlineData(SituacaoDoDocumentoDoResultado.Pronto)]
    [InlineData(SituacaoDoDocumentoDoResultado.Falhou)]
    [InlineData(SituacaoDoDocumentoDoResultado.Descartado)]
    [InlineData(SituacaoDoDocumentoDoResultado.Substituido)]
    public void Terminar_JaTerminada_DevolveFalsoSemMudar(SituacaoDoDocumentoDoResultado situacao)
    {
        DocumentoDoResultado documento = Na(situacao);
        (SituacaoDoDocumentoDoResultado, FalhaNaGeracaoDoDocumento?, DateTimeOffset?, int) antes = (documento.Situacao, documento.Falha, documento.GeradoEm, documento.Arquivos.Count);

        documento.Concluir([Arquivo()], GeradoEm.AddMinutes(1)).Should().BeFalse();
        documento.Falhar(FalhaNaGeracaoDoDocumento.TempoEsgotado).Should().BeFalse();
        documento.Descartar().Should().BeFalse();

        (documento.Situacao, documento.Falha, documento.GeradoEm, documento.Arquivos.Count).Should().Be(antes);
    }

    [Fact(DisplayName = "O documento de uma chamada guarda a chamada, sem cálculo, e a versão do modelo da habilitação")]
    public void Pedir_DeUmaChamada_GuardaAChamada()
    {
        Guid chamada = Guid.CreateVersion7();

        DocumentoDoResultado documento = DocumentoDoResultado.Pedir(
            Item(), new ChamadaDeOrigem(chamada), Versao, Resumo, Autoria(), PrazoAte, Assinantes);

        (documento.CalculoId, documento.ChamadaId, documento.VersaoDoModelo).Should()
            .Be(((Guid?)null, chamada, VersaoDoModeloDoDocumento.DaHabilitacao));
        documento.Concluir([Arquivo(AnexoDoResultado.ResultadoDaHabilitacao), Planilha(AnexoDoResultado.ResultadoDaHabilitacao)], GeradoEm)
            .Should().BeTrue();
    }

    [Theory(DisplayName = "Pedida outra emissão, o pronto fica substituído, a geração no prazo é descartada e a vencida é falha")]
    [InlineData(SituacaoDoDocumentoDoResultado.Pronto, -1, SituacaoDoDocumentoDoResultado.Substituido, null)]
    [InlineData(SituacaoDoDocumentoDoResultado.Pronto, 1, SituacaoDoDocumentoDoResultado.Substituido, null)]
    [InlineData(SituacaoDoDocumentoDoResultado.EmGeracao, -1, SituacaoDoDocumentoDoResultado.Descartado, null)]
    [InlineData(SituacaoDoDocumentoDoResultado.EmGeracao, 0, SituacaoDoDocumentoDoResultado.Falhou, FalhaNaGeracaoDoDocumento.TempoEsgotado)]
    public void EncerrarPorNovaEmissao_DocumentoQueVale_DeixaDeValer(
        SituacaoDoDocumentoDoResultado situacao, int segundosDepoisDoPrazo, SituacaoDoDocumentoDoResultado esperada, FalhaNaGeracaoDoDocumento? falha)
    {
        DocumentoDoResultado documento = Na(situacao);

        documento.EncerrarPorNovaEmissao(PrazoAte.AddSeconds(segundosDepoisDoPrazo)).Should().BeTrue();

        (documento.Situacao, documento.Falha).Should().Be((esperada, falha));
    }

    [Theory(DisplayName = "O documento que já não vale não muda quando outra emissão é pedida")]
    [InlineData(SituacaoDoDocumentoDoResultado.Falhou)]
    [InlineData(SituacaoDoDocumentoDoResultado.Descartado)]
    [InlineData(SituacaoDoDocumentoDoResultado.Substituido)]
    public void EncerrarPorNovaEmissao_DocumentoEncerrado_DevolveFalsoSemMudar(SituacaoDoDocumentoDoResultado situacao)
    {
        DocumentoDoResultado documento = Na(situacao);
        FalhaNaGeracaoDoDocumento? falha = documento.Falha;

        documento.EncerrarPorNovaEmissao(PrazoAte.AddDays(1)).Should().BeFalse();

        (documento.Situacao, documento.Falha).Should().Be((situacao, falha));
    }

    [Theory(DisplayName = "Só o documento em geração no prazo ou pronto atende o pedido com a mesma origem e os mesmos dados")]
    [InlineData(SituacaoDoDocumentoDoResultado.EmGeracao, -1, true)]
    [InlineData(SituacaoDoDocumentoDoResultado.EmGeracao, 0, false)]
    [InlineData(SituacaoDoDocumentoDoResultado.Pronto, 1, true)]
    [InlineData(SituacaoDoDocumentoDoResultado.Falhou, -1, false)]
    [InlineData(SituacaoDoDocumentoDoResultado.Descartado, -1, false)]
    [InlineData(SituacaoDoDocumentoDoResultado.Substituido, -1, false)]
    public void Atende_MesmaOrigemEDados_DependeDaSituacao(SituacaoDoDocumentoDoResultado situacao, int segundosDepoisDoPrazo, bool atende) =>
        Na(situacao).Atende(DoCalculo(), Resumo, PrazoAte.AddSeconds(segundosDepoisDoPrazo)).Should().Be(atende);

    [Fact(DisplayName = "Outra origem ou outros dados pedem emissão nova")]
    public void Atende_OutraOrigemOuOutrosDados_Nao()
    {
        DocumentoDoResultado documento = Na(SituacaoDoDocumentoDoResultado.Pronto);

        documento.Atende(new CalculoDeOrigem(Guid.CreateVersion7()), Resumo, GeradoEm).Should().BeFalse();
        documento.Atende(DoCalculo(), new string('e', 64), GeradoEm).Should().BeFalse();
    }

    [Fact(DisplayName = "O pronto conserva a data de geração e os arquivos ao ser substituído")]
    public void EncerrarPorNovaEmissao_Pronto_ConservaDataEArquivos()
    {
        DocumentoDoResultado documento = Na(SituacaoDoDocumentoDoResultado.Pronto);
        Guid[] arquivos = [.. documento.Arquivos.Select(static arquivo => arquivo.Id)];
        documento.EncerrarPorNovaEmissao(GeradoEm).Should().BeTrue();
        (documento.Situacao, documento.GeradoEm).Should().Be((SituacaoDoDocumentoDoResultado.Substituido, GeradoEm));
        documento.Arquivos.Select(static arquivo => arquivo.Id).Should().Equal(arquivos);
    }

    [Fact(DisplayName = "A lista gravada no pedido volta inteira para os arquivos, com quem ficou de fora na mesma posição")]
    public void AssinantesGravados_ComPosicaoSemAssinante_ReconstroiALista()
    {
        AssinantesDaEmissao gravados = Pedido().AssinantesGravados();

        gravados.Posicoes.Should().Equal(Assinantes.Posicoes);
        gravados.Aptos.Should().Equal(Assinantes.Aptos);
    }

    [Fact(DisplayName = "Recebe assinatura o PDF que é do documento; o arquivo de fora não")]
    public void PdfQueRecebeAssinatura_SoOPdfDoDocumento()
    {
        DocumentoDoResultado documento = Na(SituacaoDoDocumentoDoResultado.Pronto);
        Guid pdf = documento.Arquivos[0].Id;

        documento.PdfQueRecebeAssinatura(pdf)!.Id.Should().Be(pdf);
        documento.PdfQueRecebeAssinatura(Guid.CreateVersion7()).Should().BeNull();
    }

    private static CalculoDeOrigem DoCalculo() => new(Calculo);

    private static OcorrenciaDoItemDoEdital Item() => OcorrenciaDoItemDoEdital.Criar(Processo, "resultado-preliminar", 2);

    private static AutoriaDoRegistro Autoria() => new("conta-do-ceps", "Servidora de Teste", PedidoEm);
}
