namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class DocumentosDoComprovanteTests
{
    private static readonly Guid Fase = Guid.CreateVersion7();

    private static DocumentoExigido Documento(
        string nome, string? consequencia = null, bool obrigatorio = true, PapelDoFormularioDeTeste papel = PapelDoFormularioDeTeste.Inscricao) =>
        new Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios.DocumentoExigidoBuilder()
            .ComTipo(new CopiaDoTipoDeDocumento(Guid.CreateVersion7(), nome.ToUpperInvariant().Replace(' ', '_'), nome, "CAT", ProtecaoDoDocumentoDeTeste.Pessoal))
            .ComMomento(new MomentoDaExigencia(Fase, null, FormularioDeTeste.CodigoDoPapel(papel)))
            .ComAplicabilidade(new AplicabilidadeDaExigencia(Aplicabilidade.Geral, []))
            .ComIndeferimento(new IndeferimentoDoDocumento(obrigatorio, consequencia, []))
            .ComRequisitos(new RequisitosDoDocumento(FormatosPermitidos.Criar(true, null).Value!, null, null, null))
            .ComDados(null)
            .Criar().Value!;

    private static readonly CodigoDoFormulario[] FormulariosDaInscricao = [FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.Inscricao)];

    private static DocumentosDaInscricao Avaliacao(params (DocumentoExigido Documento, SituacaoDoDocumento Situacao, string? Ocorrencia)[] itens) =>
        new([.. itens.Select(static i => new DocumentoAvaliado(i.Documento, i.Situacao, null, i.Ocorrencia, [], null))],
            new Dictionary<Guid, IReadOnlyList<PendenciaDaAvaliacao>>(), [])
        {
            CodigosDosFormulariosAvaliados = FormulariosDaInscricao,
        };

    private static ArquivoConfirmado Arquivo(DocumentoExigido documento, string hash, string? ocorrencia = null, int minuto = 0) =>
        new(Guid.CreateVersion7(), Guid.CreateVersion7(), documento.Id, ocorrencia, FormatoPermitido.Pdf, 1024, hash,
            new DateTimeOffset(2026, 10, 10, 12, minuto, 0, TimeSpan.Zero));

    [Fact(DisplayName = "Cada exigência da inscrição sai com obrigatoriedade, situação e consequência escrita")]
    public void Compor_Exigencia_TrazObrigatoriedadeSituacaoEConsequencia()
    {
        DocumentoExigido laudo = Documento("Laudo médico", "RETIRA_O_ACRESCIMO");

        DocumentoDoComprovante item = DocumentosDoComprovante.Compor(Avaliacao((laudo, SituacaoDoDocumento.Pendente, null)), []).Single();

        item.Obrigatorio.Should().BeTrue();
        item.Situacao.Should().Be(SituacaoDoDocumento.Pendente.Codigo());
        item.ConsequenciaDoDescumprimento.Should().Be("Sem o documento Laudo médico, o acréscimo do Fator de Atenuação das Desigualdades de Acesso não será concedido.");
    }

    [Fact(DisplayName = "A exigência que usa o arquivo de outra sai no comprovante com o mesmo arquivo")]
    public void Compor_ArquivoDeOutra_SaiNasDuas()
    {
        DocumentoExigido historico = Documento("Historico"), escola = Documento("Escola publica");
        DocumentosDaInscricao avaliacao = Avaliacao((historico, SituacaoDoDocumento.Satisfeita, null), (escola, SituacaoDoDocumento.Satisfeita, null));
        avaliacao = avaliacao with { Itens = [avaliacao.Itens[0], avaliacao.Itens[1] with { ExigenciaDeEnvio = historico }] };

        DocumentosDoComprovante.Compor(avaliacao, [Arquivo(historico, "aaa")])
            .Select(static item => item.Arquivos.Should().ContainSingle().Which.HashSha256).Should().Equal("aaa", "aaa");
    }

    [Theory(DisplayName = "Cada consequência declarada tem texto próprio; sem consequência declarada, não há texto")]
    [InlineData("ELIMINA_DO_PROCESSO", "eliminado")]
    [InlineData("RETIRA_A_MODALIDADE", "modalidade")]
    [InlineData("RETIRA_O_ACRESCIMO", "acréscimo")]
    [InlineData(null, null)]
    public void ConsequenciaPorEscrito_PorCodigo(string? codigo, string? trecho)
    {
        string? texto = DocumentosDoComprovante.ConsequenciaPorEscrito(codigo, "RG");

        if (trecho is null)
        {
            texto.Should().BeNull();
        }
        else
        {
            texto.Should().Contain(trecho).And.Contain("RG");
        }
    }

    [Fact(DisplayName = "No grupo que exige um item ainda não cumprido, o documento facultativo continua pendente")]
    public void Compor_FacultativoEmGrupoNaoAtendido_ContinuaPendente()
    {
        DocumentoExigido rg = Documento("RG", obrigatorio: false);
        GrupoDeComprovacao grupo = new(Guid.CreateVersion7(), FormaDeComprovacao.QuantidadeMinimaDeItens, 1, null, "RETIRA_A_MODALIDADE");

        DocumentoDoComprovante item = DocumentosDoComprovante.Compor(ComGrupo(grupo, false, (rg, SituacaoDoDocumento.Pendente)), []).Single();

        item.Situacao.Should().Be(SituacaoDoDocumento.Pendente.Codigo());
    }

    [Fact(DisplayName = "O facultativo sem arquivo sai como não enviado; com arquivo e a exigência ainda pendente, segue pendente")]
    public void Compor_FacultativoAusenteOuComArquivo_RepresentaSituacao()
    {
        DocumentoExigido verificado = Documento("CadÚnico", "RETIRA_A_MODALIDADE", obrigatorio: false);
        DocumentoExigido semAceite = Documento("Laudo", "RETIRA_A_MODALIDADE", obrigatorio: false);
        DocumentoExigido ausente = Documento("Atestado", "RETIRA_A_MODALIDADE", obrigatorio: false);

        IReadOnlyList<DocumentoDoComprovante> itens = DocumentosDoComprovante.Compor(
            Avaliacao((verificado, SituacaoDoDocumento.Pendente, null), (semAceite, SituacaoDoDocumento.Pendente, null), (ausente, SituacaoDoDocumento.Pendente, null)),
            [Arquivo(verificado, "aaa")], new HashSet<(Guid, string?)> { (semAceite.Id, null) });

        itens.Should().OnlyContain(static d => d.ConsequenciaDoDescumprimento!.StartsWith("Sem o documento "));
        itens.Select(static d => d.Situacao).Should().Equal(SituacaoDoDocumento.Pendente.Codigo(), SituacaoDoDocumento.Pendente.Codigo(), DocumentosDoComprovante.SituacaoNaoEnviada);
    }

    [Fact(DisplayName = "O arquivo sem aceite conta para a exigência que o recebe e para a pessoa que o anexou")]
    public void Compor_ArquivoSemAceite_ConsideraExigenciaEPessoa()
    {
        DocumentoExigido historico = Documento("Histórico", obrigatorio: false);
        DocumentoExigido escola = Documento("Escola", obrigatorio: false);
        DocumentosDaInscricao avaliacao = Avaliacao((escola, SituacaoDoDocumento.Pendente, "membro-1"), (escola, SituacaoDoDocumento.Pendente, "membro-2"));
        avaliacao = avaliacao with { Itens = [.. avaliacao.Itens.Select(i => i with { ExigenciaDeEnvio = historico })] };

        IReadOnlyList<DocumentoDoComprovante> itens = DocumentosDoComprovante.Compor(avaliacao, [], new HashSet<(Guid, string?)> { (historico.Id, "membro-1") });

        itens.Select(static d => d.Situacao).Should().Equal(SituacaoDoDocumento.Pendente.Codigo(), DocumentosDoComprovante.SituacaoNaoEnviada);
    }

    [Fact]
    public void Compor_DocumentoSemEfeito_InformaSomenteNesseDocumento()
    {
        DocumentoExigido atestado = Documento("Atestado", "SEM_EFEITO_NO_RESULTADO");
        DocumentoExigido outro = Documento("Comprovante", "ELIMINA_DO_PROCESSO");
        IReadOnlyList<DocumentoDoComprovante> itens = DocumentosDoComprovante.Compor(
            Avaliacao((atestado, SituacaoDoDocumento.Pendente, null), (outro, SituacaoDoDocumento.Pendente, null)), []);
        itens[0].ConsequenciaDoDescumprimento.Should().Be("Sem o documento Atestado, ou se ele não for aceito, o seu resultado no processo seletivo não muda.");
        itens[1].ConsequenciaDoDescumprimento.Should().NotContain("o seu resultado no processo seletivo não muda");
    }

    [Fact(DisplayName = "A exigência que não se aplica e a de outro formulário ficam fora do comprovante da inscrição")]
    public void Compor_NaoExigidoEDeOutroFormulario_FicamFora()
    {
        DocumentoExigido aplica = Documento("RG");
        DocumentosDaInscricao avaliacao = Avaliacao(
            (aplica, SituacaoDoDocumento.Satisfeita, null),
            (Documento("CPF"), SituacaoDoDocumento.NaoExigido, null),
            (Documento("Comprovante de renda", papel: PapelDoFormularioDeTeste.IsencaoTaxa), SituacaoDoDocumento.Pendente, null));

        DocumentosDoComprovante.Compor(avaliacao, []).Select(static d => d.Nome).Should().Equal("RG");
    }

    [Fact(DisplayName = "Com dois formulários de inscrição, o comprovante traz as exigências de cada um e deixa de fora as dos demais")]
    public void Compor_DoisFormulariosDaInscricao_TrazOsDosDois()
    {
        DocumentosDaInscricao avaliacao = Avaliacao(
            (Documento("RG"), SituacaoDoDocumento.Satisfeita, null),
            (Documento("Laudo", papel: PapelDoFormularioDeTeste.Habilitacao), SituacaoDoDocumento.Pendente, null),
            (Documento("Comprovante de renda", papel: PapelDoFormularioDeTeste.IsencaoTaxa), SituacaoDoDocumento.Pendente, null))
            with
        {
            CodigosDosFormulariosAvaliados = [.. FormulariosDaInscricao, FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.Habilitacao)],
        };

        DocumentosDoComprovante.Compor(avaliacao, []).Select(static d => d.Nome).Should().Equal("RG", "Laudo");
    }

    [Fact(DisplayName = "O arquivo traz SHA-256, tamanho e formato, e só os da exigência e da ocorrência dela")]
    public void Compor_Arquivos_SoOsDaExigenciaEOcorrencia()
    {
        DocumentoExigido rg = Documento("RG");
        DocumentoExigido laudo = Documento("Laudo médico");
        DocumentosDaInscricao avaliacao = Avaliacao(
            (rg, SituacaoDoDocumento.Satisfeita, "membro-1"), (rg, SituacaoDoDocumento.Pendente, "membro-2"), (laudo, SituacaoDoDocumento.Satisfeita, null));
        IReadOnlyList<ArquivoConfirmado> arquivos = ArquivosDasOcorrencias(rg, laudo);

        IReadOnlyList<DocumentoDoComprovante> itens = DocumentosDoComprovante.Compor(avaliacao, arquivos);

        itens[0].Arquivos.Should().Equal(new ArquivoDoComprovante(new string('a', 64), 1024, "PDF"), new ArquivoDoComprovante(new string('b', 64), 1024, "PDF"));
        itens[1].Arquivos.Should().BeEmpty("o arquivo da outra ocorrência não é desta");
        itens[2].Arquivos.Should().ContainSingle().Which.HashSha256.Should().Be(new string('c', 64));
    }

    private static IReadOnlyList<ArquivoConfirmado> ArquivosDasOcorrencias(DocumentoExigido rg, DocumentoExigido laudo) =>
    [
        Arquivo(rg, new string('b', 64), "membro-1", minuto: 2),
        Arquivo(rg, new string('a', 64), "membro-1", minuto: 1),
        Arquivo(laudo, new string('c', 64)),
    ];

    private static DocumentosDaInscricao ComGrupo(
        GrupoDeComprovacao grupo, bool grupoAtendido, params (DocumentoExigido Documento, SituacaoDoDocumento Situacao)[] alternativas) =>
        new([.. alternativas.Select(a => new DocumentoAvaliado(a.Documento, a.Situacao, null, null, [grupo], null, DispensadoPeloGrupo: grupoAtendido && a.Situacao != SituacaoDoDocumento.Satisfeita))],
            new Dictionary<Guid, IReadOnlyList<PendenciaDaAvaliacao>>(), [])
        {
            CodigosDosFormulariosAvaliados = FormulariosDaInscricao,
        };

    [Fact(DisplayName = "A alternativa não enviada de um grupo que exige um item e já foi cumprido sai dispensada e sem consequência")]
    public void Compor_OuAtendido_DispensaAAlternativaNaoEnviada()
    {
        DocumentoExigido rg = Documento("RG", "ELIMINA_DO_PROCESSO");
        DocumentoExigido cnh = Documento("CNH", "ELIMINA_DO_PROCESSO");
        GrupoDeComprovacao grupo = new(Guid.CreateVersion7(), FormaDeComprovacao.QuantidadeMinimaDeItens, 1, null);

        IReadOnlyList<DocumentoDoComprovante> itens = DocumentosDoComprovante.Compor(
            ComGrupo(grupo, true, (rg, SituacaoDoDocumento.Satisfeita), (cnh, SituacaoDoDocumento.Pendente)), []);

        itens[0].Situacao.Should().Be(SituacaoDoDocumento.Satisfeita.Codigo());
        itens[1].Situacao.Should().Be(DocumentosDoComprovante.SituacaoDispensada);
        itens[1].ConsequenciaDoDescumprimento.Should().BeNull("o grupo está atendido: a CNH não precisava ser enviada");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Compor_GrupoSemEfeito_UsaPlural(bool atendido)
    {
        DocumentoExigido primeiro = Documento("Atestado");
        DocumentoExigido segundo = Documento("Comprovante");
        GrupoDeComprovacao grupo = new(Guid.CreateVersion7(), FormaDeComprovacao.QuantidadeMinimaDeItens, 1, null, "SEM_EFEITO_NO_RESULTADO");
        SituacaoDoDocumento situacao = atendido ? SituacaoDoDocumento.Satisfeita : SituacaoDoDocumento.Pendente;
        IReadOnlyList<DocumentoDoComprovante> itens = DocumentosDoComprovante.Compor(
            ComGrupo(grupo, atendido, (primeiro, situacao), (segundo, SituacaoDoDocumento.Pendente)), []);
        if (!atendido) itens[0].ConsequenciaDoDescumprimento.Should().Be("Sem os documentos exigidos (Atestado, Comprovante), ou se eles não forem aceitos, o seu resultado no processo seletivo não muda.");
        if (atendido) itens.Should().OnlyContain(static d => d.ConsequenciaDoDescumprimento == null);
        else itens[1].ConsequenciaDoDescumprimento.Should().Be(itens[0].ConsequenciaDoDescumprimento);
    }

    [Theory(DisplayName = "O documento enviado sai sem a frase da consequência")]
    [InlineData(true)]
    [InlineData(false)]
    public void Compor_Enviado_SemConsequencia(bool obrigatorio)
    {
        DocumentoExigido titulo = Documento("Titulo de eleitor", "ELIMINA_DO_PROCESSO", obrigatorio);

        DocumentoDoComprovante item = DocumentosDoComprovante.Compor(Avaliacao((titulo, SituacaoDoDocumento.Satisfeita, null)), [Arquivo(titulo, "aaa")]).Single();

        item.ConsequenciaDoDescumprimento.Should().BeNull();
    }

    [Fact(DisplayName = "No grupo que pede dois documentos, o enviado sai sem frase e o que falta mantém a do grupo")]
    public void Compor_GrupoDeDois_SoOQueFaltaTemFrase()
    {
        DocumentoExigido rg = Documento("RG"), cnh = Documento("CNH");
        GrupoDeComprovacao grupo = new(Guid.CreateVersion7(), FormaDeComprovacao.QuantidadeMinimaDeItens, 2, null, "RETIRA_A_MODALIDADE");

        IReadOnlyList<DocumentoDoComprovante> itens = DocumentosDoComprovante.Compor(
            ComGrupo(grupo, false, (rg, SituacaoDoDocumento.Satisfeita), (cnh, SituacaoDoDocumento.Pendente)), []);

        itens[0].ConsequenciaDoDescumprimento.Should().BeNull();
        itens[1].ConsequenciaDoDescumprimento.Should().StartWith("Sem os documentos exigidos (RG, CNH), você perderá a modalidade");
    }

    [Fact(DisplayName = "No grupo que exige um item ainda não cumprido, a alternativa segue pendente e a consequência do grupo vale para todas")]
    public void Compor_OuNaoAtendido_UsaAConsequenciaDoGrupo()
    {
        DocumentoExigido rg = Documento("RG");
        DocumentoExigido cnh = Documento("CNH");
        GrupoDeComprovacao grupo = new(Guid.CreateVersion7(), FormaDeComprovacao.QuantidadeMinimaDeItens, 1, null, "RETIRA_A_MODALIDADE");

        IReadOnlyList<DocumentoDoComprovante> itens = DocumentosDoComprovante.Compor(
            ComGrupo(grupo, false, (rg, SituacaoDoDocumento.Pendente), (cnh, SituacaoDoDocumento.Pendente)), []);

        itens.Should().OnlyContain(static d => d.Situacao == SituacaoDoDocumento.Pendente.Codigo());
        itens.Should().OnlyContain(static d => d.ConsequenciaDoDescumprimento!.Contains("RG, CNH") && d.ConsequenciaDoDescumprimento.Contains("modalidade"));
    }

    [Fact(DisplayName = "No grupo que exige um item com consequência própria, a alternativa mostra a do grupo, e não a própria")]
    public void Compor_OuComConsequencia_PrevaleceSobreADaAlternativa()
    {
        DocumentoExigido rg = Documento("RG", "RETIRA_O_ACRESCIMO");
        DocumentoExigido cnh = Documento("CNH");
        GrupoDeComprovacao grupo = new(Guid.CreateVersion7(), FormaDeComprovacao.QuantidadeMinimaDeItens, 1, null, "RETIRA_A_MODALIDADE");

        IReadOnlyList<DocumentoDoComprovante> itens = DocumentosDoComprovante.Compor(
            ComGrupo(grupo, false, (rg, SituacaoDoDocumento.Pendente), (cnh, SituacaoDoDocumento.Pendente)), []);

        itens.Should().OnlyContain(static d => d.ConsequenciaDoDescumprimento!.Contains("modalidade"));
    }

    [Fact(DisplayName = "No grupo que exige um item sem consequência própria, a alternativa não traz texto, mesmo declarando a própria")]
    public void Compor_OuSemConsequencia_AlternativaSemTexto()
    {
        DocumentoExigido rg = Documento("RG", "ELIMINA_DO_PROCESSO");
        DocumentoExigido cnh = Documento("CNH");
        GrupoDeComprovacao grupo = new(Guid.CreateVersion7(), FormaDeComprovacao.QuantidadeMinimaDeItens, 1, null);

        IReadOnlyList<DocumentoDoComprovante> itens = DocumentosDoComprovante.Compor(
            ComGrupo(grupo, false, (rg, SituacaoDoDocumento.Pendente), (cnh, SituacaoDoDocumento.Pendente)), []);

        itens.Should().OnlyContain(static d => d.ConsequenciaDoDescumprimento == null);
    }
}
