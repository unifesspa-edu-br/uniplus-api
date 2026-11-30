namespace Unifesspa.UniPlus.Configuracao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Kernel.Domain.Entities;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;

using static Unifesspa.UniPlus.Configuracao.Domain.UnitTests.Entities.DadoCandidatoDeTeste;

/// <summary>
/// Os valores de domínio do dado categórico do administrador: acrescentar, corrigir, reordenar,
/// ativar e desativar, e o que o dado de sistema e o de fonte do processo recusam.
/// </summary>
public sealed class DadoCandidatoValoresTests
{
    [Fact(DisplayName = "Valor de domínio em dado de fonte do processo é recusado")]
    public void AdicionarValorDominio_FonteProcesso_Recusa()
    {
        DadoCandidato dado = Criar(
            descritivo: Descritivo with { Codigo = "TIPO_DEFICIENCIA" },
            definicao: Definicao with { FonteValores = FonteValoresDado.OpcoesDoProcesso },
            binding: "CAMPO_FORMULARIO:TIPO_DEFICIENCIA").Value!;

        dado.AdicionarValorDominio("VISUAL", "Deficiência visual", 0, ativo: true)
            .Error!.Code.Should().Be(DadoValorDominioErrorCodes.NaoPermitidoForaDeFonteGlobal);
    }

    [Fact(DisplayName = "Acrescentar valor acumula as violações do código, da descrição, da orientação e da ordem")]
    public void AdicionarValorDominio_AcumulaViolacoes() =>
        Criar().Value!.AdicionarValorDominio(" ", null, -1, ativo: true, new string('x', DadoValorDominio.OrientacaoMaxLength + 1))
            .Errors.Select(static e => e.Field).Should().BeEquivalentTo(["codigo", "descricao", "orientacao", "ordem"]);

    [Fact(DisplayName = "Valor do dado do administrador desativa e reativa; o do dado de sistema, não")]
    public void DesativarValor_SoNoDadoDoAdministrador()
    {
        DadoCandidato doAdministrador = Criar().Value!;
        doAdministrador.AdicionarValorDominio("PRETA", "Preta", 0, ativo: true).IsSuccess.Should().BeTrue();

        doAdministrador.DesativarValor("PRETA").IsSuccess.Should().BeTrue();
        doAdministrador.DesativarValor("PRETA").Error!.Code.Should().Be(DadoValorDominioErrorCodes.JaDesativado);
        doAdministrador.ReativarValor("PRETA").IsSuccess.Should().BeTrue();
        doAdministrador.DesativarValor("INEXISTENTE").Error!.Code.Should().Be(DadoValorDominioErrorCodes.NaoEncontrado);

        Criar(sistema: true).Value!.DesativarValor("PRETA")
            .Error!.Code.Should().Be(DadoCandidatoErrorCodes.DefinicaoDoDadoDeSistemaTravada);
    }

    [Fact(DisplayName = "Corrigir valor troca a descrição e a orientação, inclusive de valor desativado, e preserva o código")]
    public void CorrigirValor_TrocaOsTextosEPreservaOCodigo()
    {
        DadoCandidato dado = Criar().Value!;
        dado.AdicionarValorDominio("EJA", "Educação de jovens", 3, ativo: true, "Texto antigo").IsSuccess.Should().BeTrue();
        dado.DesativarValor("EJA").IsSuccess.Should().BeTrue();

        Result resultado = dado.CorrigirValor("EJA", "  Educação de jovens e adultos ", "  Cursou o supletivo. ");

        resultado.IsSuccess.Should().BeTrue();
        DadoValorDominio valor = dado.ValoresDominioDeclarados.Single();
        (valor.Codigo, valor.Descricao, valor.Orientacao, valor.Ordem, valor.Ativo)
            .Should().Be(("EJA", "Educação de jovens e adultos", "Cursou o supletivo.", 3, false));
    }

    [Fact(DisplayName = "Corrigir valor acumula a descrição obrigatória e o tamanho da orientação")]
    public void CorrigirValor_AcumulaViolacoes()
    {
        DadoCandidato dado = Criar().Value!;
        dado.AdicionarValorDominio("EJA", "Educação de jovens", 0, ativo: true).IsSuccess.Should().BeTrue();

        Result resultado = dado.CorrigirValor("EJA", " ", new string('x', DadoValorDominio.OrientacaoMaxLength + 1));

        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().BeEquivalentTo(
        [
            ("descricao", DadoValorDominioErrorCodes.DescricaoObrigatoria),
            ("orientacao", DadoValorDominioErrorCodes.OrientacaoTamanho),
        ]);
        dado.ValoresDominioDeclarados.Single().Descricao.Should().Be("Educação de jovens");
    }

    [Fact(DisplayName = "Corrigir valor inexistente é recusado, e o dado de sistema não tem valor corrigido")]
    public void CorrigirValor_InexistenteESistema_Recusa()
    {
        DadoCandidato dado = Criar().Value!;

        dado.CorrigirValor("NAO_EXISTE", "Descrição", null).Error!.Code.Should().Be(DadoValorDominioErrorCodes.NaoEncontrado);
        Criar(sistema: true).Value!.CorrigirValor("PRETA", "Descrição", null)
            .Error!.Code.Should().Be(DadoCandidatoErrorCodes.DefinicaoDoDadoDeSistemaTravada);
    }

    [Fact(DisplayName = "Reordenar valores põe ativos e desativados na ordem da lista")]
    public void ReordenarValores_AplicaAListaInteira()
    {
        DadoCandidato dado = Criar().Value!;
        foreach ((string codigo, int ordem) in new[] { ("A", 0), ("B", 1), ("C", 2) })
        {
            dado.AdicionarValorDominio(codigo, codigo, ordem, ativo: true).IsSuccess.Should().BeTrue();
        }

        dado.DesativarValor("B").IsSuccess.Should().BeTrue();

        dado.ReordenarValores(["C", "B", "A"]).IsSuccess.Should().BeTrue();

        dado.ValoresDominioDeclarados.OrderBy(static v => v.Ordem).Select(static v => v.Codigo).Should().Equal("C", "B", "A");
        dado.ValoresDominioDeclarados.Single(static v => v.Codigo == "B").Ativo.Should().BeFalse();
    }

    [Fact(DisplayName = "Reordenar com código ausente, repetido e estranho acumula as três recusas e não muda a ordem")]
    public void ReordenarValores_ListaIncompleta_AcumulaERecusaInteira()
    {
        DadoCandidato dado = Criar().Value!;
        dado.AdicionarValorDominio("A", "A", 0, ativo: true).IsSuccess.Should().BeTrue();
        dado.AdicionarValorDominio("B", "B", 1, ativo: true).IsSuccess.Should().BeTrue();

        Result resultado = dado.ReordenarValores(["A", "A", "Z"]);

        resultado.Errors.Select(static e => e.Error.Code).Should().BeEquivalentTo(
        [
            DadoValorDominioErrorCodes.OrdemComCodigoDesconhecido,
            DadoValorDominioErrorCodes.OrdemComCodigoRepetido,
            DadoValorDominioErrorCodes.OrdemSemTodosOsValores,
        ]);
        dado.ValoresDominioDeclarados.OrderBy(static v => v.Ordem).Select(static v => v.Codigo).Should().Equal("A", "B");
    }

    [Fact(DisplayName = "Recusas de códigos na ordem não repetem os valores enviados")]
    public void ReordenarValores_CodigosDesconhecidosERepetidos_NaoEcoa()
    {
        DadoCandidato dado = Criar().Value!;
        dado.AdicionarValorDominio("VALOR_EXISTENTE", "Valor", 0, ativo: true).IsSuccess.Should().BeTrue();

        Result resultado = dado.ReordenarValores(["VALOR_EXISTENTE", "VALOR_EXISTENTE", "VALOR_DESCONHECIDO"]);

        FieldError desconhecido = resultado.Errors.Single(e => e.Error.Code == DadoValorDominioErrorCodes.OrdemComCodigoDesconhecido);
        FieldError repetido = resultado.Errors.Single(e => e.Error.Code == DadoValorDominioErrorCodes.OrdemComCodigoRepetido);
        desconhecido.Field.Should().Be("codigos");
        desconhecido.Error.Message.Should().NotContain("VALOR_DESCONHECIDO");
        repetido.Field.Should().Be("codigos");
        repetido.Error.Message.Should().NotContain("VALOR_EXISTENTE");
    }

    [Fact(DisplayName = "Reordenar com código nulo ou em branco recusa com mensagem própria")]
    public void ReordenarValores_CodigoEmBranco_RecusaComMensagemClara()
    {
        DadoCandidato dado = Criar().Value!;
        dado.AdicionarValorDominio("A", "A", 0, ativo: true).IsSuccess.Should().BeTrue();

        Result resultado = dado.ReordenarValores(["A", null!, "  "]);

        resultado.Errors.Select(static e => e.Error.Message).Should().Contain(static m => m.Contains("em branco", StringComparison.Ordinal));
        resultado.Errors.Select(static e => e.Error.Message).Should().NotContain(static m => m.Contains("não tem os valores", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "Reordenar valores do dado de sistema é recusado")]
    public void ReordenarValores_DadoDeSistema_Recusa() =>
        Criar(sistema: true).Value!.ReordenarValores([])
            .Error!.Code.Should().Be(DadoCandidatoErrorCodes.DefinicaoDoDadoDeSistemaTravada);

    [Fact(DisplayName = "AdicionarValorDominio em categórico Declarado exige e aceita descrição")]
    public void AdicionarValorDominio_CategoricoDeclarado_Aceita()
    {
        DadoCandidato dado = Criar().Value!;

        Result resultado = dado.AdicionarValorDominio("PRETA", "Autodeclaração de cor/raça preta.", 0, ativo: true);

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        dado.ValoresDominioDeclarados.Should().ContainSingle(v =>
            v.Codigo == "PRETA" && v.Descricao == "Autodeclaração de cor/raça preta." && v.Ordem == 0 && v.Ativo);
    }

    [Fact(DisplayName = "AdicionarValorDominio fora de categórico é rejeitado")]
    public void AdicionarValorDominio_ForaDeCategorico_Falha()
    {
        DadoCandidato dado = Criar(
            descritivo: Descritivo with { Codigo = "PCD" },
            definicao: Definicao with { Dominio = TipoDoDado.SimOuNao, FonteValores = null },
            binding: "CAMPO_FORMULARIO:PCD").Value!;

        Result resultado = dado.AdicionarValorDominio("SIM", "Descrição", 0, ativo: true);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(DadoValorDominioErrorCodes.NaoPermitidoForaDeCategorico);
    }

    [Fact(DisplayName = "AdicionarValorDominio com código duplicado (comparação ordinal) é rejeitado")]
    public void AdicionarValorDominio_CodigoDuplicado_Falha()
    {
        DadoCandidato dado = Criar().Value!;
        dado.AdicionarValorDominio("PRETA", "Descrição", 0, ativo: true).IsSuccess.Should().BeTrue();

        Result resultado = dado.AdicionarValorDominio("PRETA", "Outra descrição", 1, ativo: true);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(DadoValorDominioErrorCodes.CodigoDuplicado);
        resultado.Errors.Single().Field.Should().Be("codigo");
        resultado.Error.Message.Should().NotContain("PRETA");
    }

    [Fact(DisplayName = "AdicionarValorDominio sem descrição quando a origem é Declarado é rejeitado")]
    public void AdicionarValorDominio_SemDescricaoDeclarado_Falha()
    {
        DadoCandidato dado = Criar().Value!;

        Result resultado = dado.AdicionarValorDominio("PRETA", null, 0, ativo: true);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(DadoValorDominioErrorCodes.DescricaoObrigatoria);
    }

    [Fact(DisplayName = "AdicionarValorDominio sem descrição quando a origem é Derivado é aceito")]
    public void AdicionarValorDominio_SemDescricaoDerivado_Aceita()
    {
        DadoCandidato dado = Criar(
            descritivo: Descritivo with { Codigo = "DADO_DERIVADO" },
            definicao: Definicao with { Dominio = TipoDoDado.Opcao },
            origem: OrigemDado.Calculado,
            binding: "REGRA_DE_CALCULO:DADO_DERIVADO").Value!;

        Result resultado = dado.AdicionarValorDominio("X", null, 0, ativo: true);

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
    }

    [Fact(DisplayName = "AdicionarValorDominio com código em branco é rejeitado")]
    public void AdicionarValorDominio_CodigoEmBranco_Falha()
    {
        DadoCandidato dado = Criar().Value!;

        Result resultado = dado.AdicionarValorDominio("   ", "Descrição", 0, ativo: true);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(DadoValorDominioErrorCodes.CodigoObrigatorio);
    }

    [Fact(DisplayName = "AdicionarValorDominio com ordem negativa é rejeitado")]
    public void AdicionarValorDominio_OrdemNegativa_Falha()
    {
        DadoCandidato dado = Criar().Value!;

        Result resultado = dado.AdicionarValorDominio("PRETA", "Descrição", -1, ativo: true);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(DadoValorDominioErrorCodes.OrdemInvalida);
    }

    [Fact(DisplayName = "AdicionarValorDominio sem ordem é recusado no campo ordem e nada é acrescentado")]
    public void AdicionarValorDominio_OrdemNaoInformada_RecusaNoCampoOrdem()
    {
        DadoCandidato dado = Criar().Value!;

        Result resultado = dado.AdicionarValorDominio("PRETA", "Descrição", null, ativo: true);

        FieldError recusa = resultado.Errors.Should().ContainSingle().Subject;
        (recusa.Field, recusa.Error.Code, recusa.Error.Message).Should()
            .Be(("ordem", CodigosDeValidacao.Obrigatorio, "Informe a ordem do valor de domínio."));
        dado.ValoresDominioDeclarados.Should().BeEmpty();
    }

    [Fact(DisplayName = "AdicionarValorDominio com ordem zero é aceito")]
    public void AdicionarValorDominio_OrdemZero_Aceita()
    {
        DadoCandidato dado = Criar().Value!;

        dado.AdicionarValorDominio("PRETA", "Descrição", 0, ativo: true).IsSuccess.Should().BeTrue();

        dado.ValoresDominioDeclarados.Single().Ordem.Should().Be(0);
    }

    [Fact(DisplayName = "Reordenar sem a lista de códigos é recusado como obrigatório e não muda a ordem")]
    public void ReordenarValores_ListaAusente_RecusaComoObrigatorio()
    {
        DadoCandidato dado = Criar().Value!;
        dado.AdicionarValorDominio("A", "A", 0, ativo: true).IsSuccess.Should().BeTrue();
        dado.AdicionarValorDominio("B", "B", 1, ativo: true).IsSuccess.Should().BeTrue();

        Result resultado = dado.ReordenarValores(null);

        FieldError recusa = resultado.Errors.Should().ContainSingle().Subject;
        (recusa.Field, recusa.Error.Code).Should().Be(("codigos", CodigosDeValidacao.Obrigatorio));
        dado.ValoresDominioDeclarados.OrderBy(static v => v.Ordem).Select(static v => v.Codigo).Should().Equal("A", "B");
    }

    [Fact(DisplayName = "Reordenar com lista vazia declara nenhum código: só é aceita quando o dado não tem valores")]
    public void ReordenarValores_ListaVazia_DeclaraNenhumCodigo()
    {
        DadoCandidato semValores = Criar().Value!;
        DadoCandidato comValor = Criar().Value!;
        comValor.AdicionarValorDominio("A", "A", 0, ativo: true).IsSuccess.Should().BeTrue();

        semValores.ReordenarValores([]).IsSuccess.Should().BeTrue();
        comValor.ReordenarValores([]).Errors.Should().ContainSingle(e => e.Error.Code == DadoValorDominioErrorCodes.OrdemSemTodosOsValores);
    }

    // ─── Sem remoção lógica (EntityBase puro: o dado é desativado, nunca apagado) ──
}
