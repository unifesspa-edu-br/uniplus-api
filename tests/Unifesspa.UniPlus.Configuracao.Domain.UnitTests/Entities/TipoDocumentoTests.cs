namespace Unifesspa.UniPlus.Configuracao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;

public sealed class TipoDocumentoTests
{
    private const string Codigo = "LAUDO_MEDICO";
    private const string Nome = "Laudo médico";
    private const string Categoria = "SAUDE";

    [Fact]
    public void Criar_FormatosDesconhecidoERepetido_RecusaCadaPosicao()
    {
        DeclaracaoDoTipoDocumento declaracao = new DeclaracaoDoTipoDocumento(Codigo, Nome, null, Categoria, ["PDF", "XPTO", "PDF"], 1024, ClassificacaoDeProtecao.Pessoal, "Comprovação documental.", HipoteseLegalTratamento.CumprimentoObrigacaoLegal);
        Result<TipoDocumento> resultado = TipoDocumento.Criar(declaracao);

        resultado.Errors.Select(erro => erro.Field).Should().Equal("formatosAceitos[1]", "formatosAceitos[2]");
    }

    [Fact]
    public void Criar_FormatosValidos_GuardaEnums()
    {
        DeclaracaoDoTipoDocumento declaracao = new DeclaracaoDoTipoDocumento(Codigo, Nome, null, Categoria, ["PDF", "JPEG"], 1024, ClassificacaoDeProtecao.Pessoal, "Comprovação documental.", HipoteseLegalTratamento.CumprimentoObrigacaoLegal);
        TipoDocumento tipo = TipoDocumento.Criar(declaracao).Value!;

        tipo.FormatosAceitos.Should().Equal(FormatoDoTipoDeDocumento.Pdf, FormatoDoTipoDeDocumento.Jpeg);
    }

    private static Result<TipoDocumento> Criar(
        string codigo = Codigo,
        string nome = Nome,
        string? descricao = null,
        string categoria = Categoria,
        IReadOnlyList<string>? formatosAceitos = null,
        long? tamanhoMaximoBytes = 10 * 1024 * 1024) =>
        TipoDocumento.Criar(new DeclaracaoDoTipoDocumento(codigo, nome, descricao, categoria, formatosAceitos ?? ["PDF", "JPEG"], tamanhoMaximoBytes, ClassificacaoProtecao: ClassificacaoDeProtecao.Pessoal, FinalidadeTratamento: "Comprovação documental do candidato.", HipoteseLegal: HipoteseLegalTratamento.CumprimentoObrigacaoLegal));

    [Fact]
    public void Criar_JpegELimiteLegadoGrande_RecusaOTamanho()
    {
        const long limiteLegado = 2048L * 1024 * 1024;
        Result<TipoDocumento> resultado = Criar(formatosAceitos: ["JPEG"], tamanhoMaximoBytes: limiteLegado);

        resultado.Error!.Code.Should().Be(TipoDocumentoErrorCodes.TamanhoMaximoInvalido);
        resultado.Error.Message.Should().Contain("2048 MB").And.Contain("20 MB");
        Criar(formatosAceitos: ["JPEG"]).Value!.FormatosAceitos.Should().Equal(FormatoDoTipoDeDocumento.Jpeg);
    }

    [Fact(DisplayName = "Criação sem formato e tamanho recusa os dois campos juntos")]
    public void Criar_SemFormatoETamanho_RecusaOsDoisCampos()
    {
        Result<TipoDocumento> resultado = TipoDocumento.Criar(new DeclaracaoDoTipoDocumento(Codigo, Nome, null, Categoria, null, null, ClassificacaoDeProtecao.Pessoal, "Comprovação documental.", HipoteseLegalTratamento.CumprimentoObrigacaoLegal));

        resultado.IsFailure.Should().BeTrue();
        resultado.Errors.Select(erro => erro.Field).Should().BeEquivalentTo("formatosAceitos", "tamanhoMaximoBytes");
    }

    [Theory(DisplayName = "Foto 3x4 aceita JPEG e PNG e recusa PDF")]
    [InlineData("JPEG,PNG", true)]
    [InlineData("PDF", false)]
    public void Criar_Foto3x4_ConfereOsFormatos(string formatos, bool aceito)
    {
        ArgumentNullException.ThrowIfNull(formatos);
        Result<TipoDocumento> resultado = Criar(codigo: "FOTO_3X4", formatosAceitos: formatos.Split(','));

        resultado.IsSuccess.Should().Be(aceito);
    }

    [Fact(DisplayName = "Criar com dados válidos preenche os campos e fica ativo com Guid v7")]
    public void Criar_DadosValidos_Preenche()
    {
        TipoDocumento tipo = Criar(descricao: "Laudo emitido por profissional de saúde").Value!;

        tipo.Id.Should().NotBe(Guid.Empty);
        tipo.Codigo.Valor.Should().Be(Codigo);
        tipo.Nome.Should().Be(Nome);
        tipo.Descricao.Should().Be("Laudo emitido por profissional de saúde");
        tipo.Categoria.Should().Be("SAUDE");
        tipo.FormatosAceitos.Should().Equal(FormatoDoTipoDeDocumento.Pdf, FormatoDoTipoDeDocumento.Jpeg);
        tipo.TamanhoMaximoBytes.Should().Be(10 * 1024 * 1024);
        tipo.IsDeleted.Should().BeFalse();
    }

    [Fact(DisplayName = "Criar sem descrição é aceito")]
    public void Criar_SemOpcionais_Aceita()
    {
        TipoDocumento tipo = Criar(descricao: null).Value!;

        tipo.Descricao.Should().BeNull();
    }

    [Theory(DisplayName = "Código ausente ou em branco é rejeitado")]
    [InlineData("")]
    [InlineData("   ")]
    public void Criar_SemCodigo_Falha(string codigo)
    {
        Result<TipoDocumento> resultado = Criar(codigo: codigo);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(TipoDocumentoErrorCodes.CodigoObrigatorio);
    }

    [Theory(DisplayName = "Código no formato fechado é aceito")]
    [InlineData("RG")]
    [InlineData("LAUDO_MEDICO")]
    [InlineData("DECLARACAO_IRPF_2025")]
    [InlineData("LEI_12711")]
    public void Criar_CodigoNoFormato_Aceita(string codigo)
    {
        Result<TipoDocumento> resultado = Criar(codigo: codigo);

        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.Codigo.Valor.Should().Be(codigo);
    }

    [Theory(DisplayName = "Código fora do formato fechado é rejeitado")]
    [InlineData("01", "começa com dígito — é a numeração sequencial que o formato barra")]
    [InlineData("1", "dígito único")]
    [InlineData("laudo_medico", "minúsculas")]
    [InlineData("LAUDO-MEDICO", "hífen fora do alfabeto aceito")]
    [InlineData("LAUDO MEDICO", "espaço")]
    [InlineData("L__A", "sublinhados consecutivos")]
    [InlineData("_RG", "começa com sublinhado")]
    [InlineData("LAUDO_MÉDICO", "acentuação")]
    public void Criar_CodigoForaDoFormato_Falha(string codigo, string motivo)
    {
        Result<TipoDocumento> resultado = Criar(codigo: codigo);

        resultado.IsFailure.Should().BeTrue(motivo);
        resultado.Error!.Code.Should().Be(TipoDocumentoErrorCodes.CodigoFormatoInvalido, motivo);
    }

    [Fact(DisplayName = "Código acima do tamanho máximo é rejeitado pelo formato")]
    public void Criar_CodigoLongo_Falha()
    {
        Result<TipoDocumento> resultado = Criar(codigo: new string('A', 51));

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(TipoDocumentoErrorCodes.CodigoFormatoInvalido);
    }

    [Fact(DisplayName = "Erro de formato é distinguível do de código obrigatório")]
    public void Criar_CodigoForaDoFormato_NaoUsaCodigoObrigatorio()
    {
        Result<TipoDocumento> resultado = Criar(codigo: "01");

        resultado.Error!.Code.Should().NotBe(TipoDocumentoErrorCodes.CodigoObrigatorio);
        resultado.Error!.Code.Should().NotBe(TipoDocumentoErrorCodes.CodigoJaExiste);
    }

    [Theory(DisplayName = "Nome ausente ou em branco é rejeitado")]
    [InlineData("")]
    [InlineData("   ")]
    public void Criar_SemNome_Falha(string nome)
    {
        Result<TipoDocumento> resultado = Criar(nome: nome);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(TipoDocumentoErrorCodes.NomeObrigatorio);
    }

    [Theory(DisplayName = "Categoria fora do formato de código é rejeitada (numérico, PascalCase, acento)")]
    [InlineData("1")]
    [InlineData("Saude")]
    [InlineData("SAÚDE")]
    [InlineData("SAUDE-GERAL")]
    public void Criar_CategoriaForaDoFormato_Falha(string categoria)
    {
        Result<TipoDocumento> resultado = Criar(categoria: categoria);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(TipoDocumentoErrorCodes.CategoriaFormatoInvalido);
    }

    [Theory(DisplayName = "Categoria em branco é rejeitada como obrigatória, não como formato")]
    [InlineData("")]
    [InlineData("   ")]
    public void Criar_CategoriaEmBranco_Falha(string categoria)
    {
        Result<TipoDocumento> resultado = Criar(categoria: categoria);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(TipoDocumentoErrorCodes.CategoriaObrigatoria);
    }

    [Fact(DisplayName = "Categoria bem formada fora do catálogo é aceita pelo agregado — quem confere existência é o handler")]
    public void Criar_CategoriaBemFormadaForaDoCatalogo_Aceita()
    {
        Result<TipoDocumento> resultado = Criar(categoria: "DOCUMENTO_MILITAR");

        resultado.IsSuccess.Should().BeTrue(
            "o agregado não conhece mais o roster: validar existência exigiria I/O, que o domínio não faz");
        resultado.Value!.Categoria.Should().Be("DOCUMENTO_MILITAR");
    }

    [Fact(DisplayName = "Categoria com espaços nas pontas é recusada")]
    public void Criar_CategoriaComEspacos_Recusa()
    {
        Result<TipoDocumento> resultado = Criar(categoria: "  RENDA  ");

        resultado.Error!.Code.Should().Be(TipoDocumentoErrorCodes.CategoriaFormatoInvalido);
    }

    [Theory(DisplayName = "Tamanho máximo zero ou negativo é rejeitado; positivo é aceito")]
    [InlineData(0, false)]
    [InlineData(-5, false)]
    [InlineData(10, true)]
    public void Criar_TamanhoMaximo_ValidaPositividade(int bytes, bool deveAceitar)
    {
        Result<TipoDocumento> resultado = Criar(tamanhoMaximoBytes: bytes);

        resultado.IsSuccess.Should().Be(deveAceitar);
        if (!deveAceitar)
        {
            resultado.Error!.Code.Should().Be(TipoDocumentoErrorCodes.TamanhoMaximoInvalido);
        }
    }

    // ── Acumulação (ADR-0125) ──────────────────────────────────────────────────

    /// <summary>
    /// Antes: ValidarCampos retornava no primeiro campo inválido, mascarando as
    /// demais violações — paridade com o FluentValidation removido, que
    /// reportava cada campo em separado.
    /// </summary>
    [Fact(DisplayName = "Código, nome, categoria e tamanho máximo inválidos ao mesmo tempo acumulam as quatro violações rotuladas")]
    public void Criar_QuatroCamposInvalidos_AcumulaAsQuatroViolacoesRotuladas()
    {
        Result<TipoDocumento> resultado = TipoDocumento.Criar(new DeclaracaoDoTipoDocumento(
            "", "", null, "1", ["PDF"], 0, ClassificacaoProtecao: ClassificacaoDeProtecao.Pessoal, FinalidadeTratamento: "Comprovação documental do candidato.", HipoteseLegal: HipoteseLegalTratamento.CumprimentoObrigacaoLegal));

        resultado.IsFailure.Should().BeTrue();
        resultado.Errors.Should().HaveCount(4);
        resultado.Errors[0].Field.Should().Be("codigo");
        resultado.Errors[0].Error.Code.Should().Be(TipoDocumentoErrorCodes.CodigoObrigatorio);
        resultado.Errors[1].Field.Should().Be("nome");
        resultado.Errors[1].Error.Code.Should().Be(TipoDocumentoErrorCodes.NomeObrigatorio);
        resultado.Errors[2].Field.Should().Be("categoria");
        resultado.Errors[2].Error.Code.Should().Be(TipoDocumentoErrorCodes.CategoriaFormatoInvalido);
        resultado.Errors[3].Field.Should().Be("tamanhoMaximoBytes");
        resultado.Errors[3].Error.Code.Should().Be(TipoDocumentoErrorCodes.TamanhoMaximoInvalido);
    }

    [Fact(DisplayName = "Campos obrigatórios nulos não lançam — devolvem a violação de domínio")]
    public void Criar_CamposObrigatoriosNulos_NaoLancaEDevolveViolacaoDeDominio()
    {
        Result<TipoDocumento> resultado = TipoDocumento.Criar(new DeclaracaoDoTipoDocumento(
            null, null, null, null, null, null, default, null, default));

        resultado.IsFailure.Should().BeTrue();
        resultado.Errors.Select(erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("codigo", TipoDocumentoErrorCodes.CodigoObrigatorio),
            ("nome", TipoDocumentoErrorCodes.NomeObrigatorio),
            ("categoria", TipoDocumentoErrorCodes.CategoriaObrigatoria),
            ("formatosAceitos", TipoDocumentoErrorCodes.FormatosAceitosObrigatorios),
            ("tamanhoMaximoBytes", TipoDocumentoErrorCodes.TamanhoMaximoObrigatorio),
            ("classificacaoProtecao", TipoDocumentoErrorCodes.ProtecaoObrigatoria),
            ("finalidadeTratamento", TipoDocumentoErrorCodes.ProtecaoObrigatoria),
            ("hipoteseLegal", TipoDocumentoErrorCodes.ProtecaoObrigatoria));
    }

    /// <summary>
    /// O limite vale sobre o valor já normalizado (Trim), não sobre o bruto —
    /// FluentValidation media o bruto; essa era uma divergência real entre as duas
    /// camadas que o domínio como fonte única elimina.
    /// </summary>
    [Fact(DisplayName = "Descrição com 1000 caracteres úteis mais espaços nas pontas é aceita")]
    public void Criar_DescricaoNoLimiteComEspacosNasPontas_Aceita()
    {
        TipoDocumento tipo = Criar(descricao: "  " + new string('a', 1000) + "  ").Value!;

        tipo.Descricao.Should().Be(new string('a', 1000));
    }

    [Fact(DisplayName = "Atualizar troca os atributos editáveis, inclusive o código (editável)")]
    public void Atualizar_AlteraAtributos_InclusiveCodigo()
    {
        TipoDocumento tipo = Criar(codigo: "CIN", categoria: "IDENTIFICACAO").Value!;
        Guid idOriginal = tipo.Id;

        Result resultado = tipo.Atualizar(new DeclaracaoDoTipoDocumento(
            "CIN_NOVO", "Carteira de Identidade Nacional", "Documento unificado", "IDENTIFICACAO", ["PDF"], 5 * 1024 * 1024, ClassificacaoProtecao: ClassificacaoDeProtecao.Pessoal, FinalidadeTratamento: "Comprovação documental do candidato.", HipoteseLegal: HipoteseLegalTratamento.CumprimentoObrigacaoLegal));

        resultado.IsSuccess.Should().BeTrue();
        tipo.Codigo.Valor.Should().Be("CIN_NOVO");
        tipo.Nome.Should().Be("Carteira de Identidade Nacional");
        tipo.Categoria.Should().Be("IDENTIFICACAO");
        tipo.Id.Should().Be(idOriginal, "o Id é imutável mesmo com o código editável");
    }

    // ── Proteção do documento ──────────────────────────────────────────────────

    private static Result<TipoDocumento> CriarComProtecao(
        CodigoInformado<ClassificacaoDeProtecao> classificacao, string? finalidade, CodigoInformado<HipoteseLegalTratamento> hipotese) =>
        TipoDocumento.Criar(new DeclaracaoDoTipoDocumento(Codigo, Nome, null, Categoria, ["PDF"], 10 * 1024 * 1024, classificacao, finalidade, hipotese));

    [Fact(DisplayName = "Criar sem classificação, finalidade e hipótese legal recusa os três como proteção obrigatória")]
    public void Criar_SemProtecao_RecusaOsTresCampos()
    {
        Result<TipoDocumento> resultado = CriarComProtecao(null, null, null);

        resultado.IsFailure.Should().BeTrue();
        resultado.Errors.Select(e => e.Field).Should().Equal("classificacaoProtecao", "finalidadeTratamento", "hipoteseLegal");
        resultado.Errors.Should().AllSatisfy(e => e.Error.Code.Should().Be(TipoDocumentoErrorCodes.ProtecaoObrigatoria));
    }

    [Fact(DisplayName = "Criar com a proteção declarada guarda a classificação, a finalidade aparada e a hipótese")]
    public void Criar_ComProtecao_Guarda()
    {
        TipoDocumento tipo = CriarComProtecao(
            ClassificacaoDeProtecao.Sensivel, "  Comprovação do atendimento especializado.  ", HipoteseLegalTratamento.TutelaDaSaude).Value!;

        tipo.ClassificacaoProtecao.Should().Be(ClassificacaoDeProtecao.Sensivel);
        tipo.FinalidadeTratamento.Should().Be("Comprovação do atendimento especializado.");
        tipo.HipoteseLegal.Should().Be(HipoteseLegalTratamento.TutelaDaSaude);
    }

    [Theory(DisplayName = "Hipótese que não cabe na classificação é recusada: art. 11 para sensível, art. 7º para os demais")]
    [InlineData(ClassificacaoDeProtecao.Sensivel, HipoteseLegalTratamento.InteresseLegitimo)]
    [InlineData(ClassificacaoDeProtecao.Pessoal, HipoteseLegalTratamento.PrevencaoAFraude)]
    public void Criar_HipoteseIncompativel_Recusa(ClassificacaoDeProtecao classificacao, HipoteseLegalTratamento hipotese)
    {
        Result<TipoDocumento> resultado = CriarComProtecao(classificacao, "Comprovação documental.", hipotese);

        resultado.Errors.Should().ContainSingle();
        resultado.Errors[0].Field.Should().Be("hipoteseLegal");
        resultado.Errors[0].Error.Code.Should().Be(TipoDocumentoErrorCodes.HipoteseLegalIncompativelComClassificacao);
    }

    [Fact(DisplayName = "Finalidade acima do limite é recusada")]
    public void Criar_FinalidadeAcimaDoLimite_Recusa()
    {
        Result<TipoDocumento> resultado = CriarComProtecao(
            ClassificacaoDeProtecao.Pessoal, new string('a', 501), HipoteseLegalTratamento.CumprimentoObrigacaoLegal);

        resultado.Errors.Should().ContainSingle();
        resultado.Errors[0].Error.Code.Should().Be(TipoDocumentoErrorCodes.FinalidadeTratamentoTamanho);
    }

    [Fact(DisplayName = "Classificação e hipótese fora do vocabulário fechado são recusadas, cada uma no seu campo")]
    public void Criar_ForaDoVocabulario_Recusa()
    {
        Result<TipoDocumento> resultado = CriarComProtecao(
            CodigoInformado<ClassificacaoDeProtecao>.Ler("INEXISTENTE"), "Comprovação documental.", CodigoInformado<HipoteseLegalTratamento>.Ler("INEXISTENTE"));

        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("classificacaoProtecao", TipoDocumentoErrorCodes.ClassificacaoProtecaoInvalida),
            ("hipoteseLegal", TipoDocumentoErrorCodes.HipoteseLegalInvalida));
    }
}
