namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Xunit;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.ColetaLidaDeTeste;

/// <summary>
/// A leitura da coleta acumula as recusas independentes, recusa a parte antes da fábrica do domínio e leva o formulário recusado aos
/// códigos recusados, sem causa nova para quem o cita.
/// </summary>
public sealed class LeituraDaColetaComRecusasTests
{
    [Fact(DisplayName = "O dado sem declaração no catálogo recusa o campo do dado no item, e o item seguinte conforme continua declarado")]
    public void DadoInexistente_RecusaOItem_ENaoImpedeOSeguinte()
    {
        ColetaLida lida = Ler(DoFormulario(0).ComItens(Item(0, "DADO_QUE_NAO_EXISTE", 1), Item(1, Renda, 2)));

        lida.Coleta.Campos.Select(static campo => campo.DadoCodigo).Should().Equal(Renda);
        Causas(lida).Should().Equal(("/formularios/0/itens/0/codigoDoDado", "ItemFormulario.DadoDesconhecido"));
        lida.Origem.PartesRecusadas.Should().ContainSingle().Which.Chave.Should().Be("DADO_QUE_NAO_EXISTE");
    }

    [Fact(DisplayName = "As causas independentes do mesmo item voltam juntas: o rótulo ausente, a obrigatoriedade inválida e o dado repetido")]
    public void CausasIndependentes_Acumulam()
    {
        ItemNoDocumento defeituoso = Item(1, Renda, 2) with { Rotulo = null, Obrigatoriedade = new("TALVEZ", null) };

        ColetaLida lida = Ler(DoFormulario(0).ComItens(Item(0, Renda, 1), defeituoso));

        Causas(lida).Select(static causa => causa.Ponteiro).Should().Contain(
            ["/formularios/0/itens/1/rotulo", "/formularios/0/itens/1/obrigatoriedade", "/formularios/0/itens/1/codigoDoDado"]);
        lida.Coleta.Campos.Should().ContainSingle();
    }

    [Fact(DisplayName = "A cópia do catálogo incompleta recusa o dado como pendência de proteção, sem a exceção da fábrica")]
    public void CopiaDoCatalogoIncompleta_RecusaSemExcecao()
    {
        Func<ColetaLida> ler = () => Ler(CadastrosDaColeta(copiaDaRendaCompleta: false), DoFormulario(0).ComItens(Item(0, Renda, 1)));

        ColetaLida lida = ler.Should().NotThrow().Subject;
        lida.Coleta.Campos.Should().BeEmpty();
        Causas(lida).Should().Equal(("/formularios/0/itens/0/codigoDoDado", ProcessoSeletivoErrorCodes.DadoComProtecaoPendente));
    }

    [Fact(DisplayName = "O formulário recusado é registrado como não adotado e leva as causas das partes dele, sem a causa de formulário inexistente")]
    public void FormularioRecusado_ERegistradoComoNaoAdotado()
    {
        FormularioNoDocumento defeituoso = DoFormulario(0, "com defeito");

        ColetaLida lida = Ler(defeituoso.ComItens(Item(0, Renda, 1) with { Rotulo = null }));

        lida.Coleta.Formularios.Should().BeEmpty();
        lida.Coleta.Campos.Should().BeEmpty();
        lida.Origem.FormularioPodeTerFicadoDeFora("com defeito").Should().BeTrue();
        lida.Origem.DadoEnviadoSemAdocao(Renda).Should().BeTrue();
        lida.Origem.PartesRecusadas.Select(static parte => parte.Caminho).Should().OnlyContain(caminho => caminho == "formularios");
        Causas(lida).Select(static causa => causa.Ponteiro).Should().Contain("/formularios/0/itens/0/rotulo");
    }

    [Fact(DisplayName = "A fase que o documento não tem recusa o campo da chave do formulário, sem repetir o texto digitado")]
    public void FaseInexistente_RecusaOCampoDaChave()
    {
        ColetaLida lida = Ler(DoFormulario(0, fase: "fase-digitada"));

        lida.Coleta.Formularios.Should().BeEmpty();
        Causas(lida).Should().Equal(("/formularios/0/faseChave", "FormularioProcesso.FaseForaDoCronograma"));
        lida.Origem.PartesRecusadas.Select(static parte => parte.Causa.Error.Message).Should().NotContain(mensagem => mensagem.Contains("digitada", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "O código repetido é recusado no segundo formulário, sem repetir o código na mensagem")]
    public void CodigoRepetido_RecusaOCampoDoSegundoFormulario()
    {
        ColetaLida lida = Ler(DoFormulario(0, "INSCRICAO"), DoFormulario(1, "INSCRICAO"));

        lida.Coleta.Formularios.Should().ContainSingle();
        Causas(lida).Should().Equal(("/formularios/1/codigo", "FormularioProcesso.CodigoDuplicado"));
        lida.Origem.PartesRecusadas.Should().ContainSingle().Which.Causa.Error.Message.Should().NotContain("INSCRICAO");
    }

    [Fact(DisplayName = "O termo cuja versão o cadastro não tem é recusado no campo do termo, e o formulário que o usa continua declarado")]
    public void TermoSemVersaoNoCadastro_ERecusadoNoTermo()
    {
        ColetaLida lida = Ler(DoFormulario(0).ComTermos(TermoExigido(0, "VERACIDADE", "TERMO_QUE_NAO_EXISTE", 1)));

        lida.Coleta.TermosExigidos.Should().BeEmpty();
        lida.Coleta.Formularios.Should().ContainSingle();
        Causas(lida).Should().Equal(("/formularios/0/termos/0/termoCodigo", TermoExigidoFormularioErrorCodes.VersaoNaoEncontrada));
    }

    [Fact(DisplayName = "A referência temporal é declarada como veio, e a data ausente numa data específica é recusada no campo")]
    public void ReferenciaTemporal_ELidaComoDeclarada_ERecusadaNoCampo()
    {
        DeclaracoesDoDocumento declarada = new(DocumentoLidoDeTeste.Identificacao(), Fases()) { ReferenciaTemporal = new("DATA_ESPECIFICA", "2027-03-01", null) };
        DeclaracoesDoDocumento semData = new(DocumentoLidoDeTeste.Identificacao(), Fases()) { ReferenciaTemporal = new("DATA_ESPECIFICA", null, null) };

        ColetaLida lida = Ler(declarada, CadastrosDaColeta());
        ColetaLida recusada = Ler(semData, CadastrosDaColeta());

        lida.Coleta.ReferenciaTemporalDados!.Data.Should().Be(new DateOnly(2027, 3, 1));
        recusada.Coleta.ReferenciaTemporalDados.Should().BeNull();
        Causas(recusada).Should().Equal(("/coleta/referenciaTemporalDosDados/data", "ReferenciaTemporalDados.DataIncoerenteComTipo"));
    }

    [Fact(DisplayName = "O dado calculado repetido é recusado na segunda ocorrência, e a primeira vale")]
    public void CalculoRepetido_ERecusadoNaSegunda()
    {
        ColetaLida lida = LerCalculos(Calculo(0, BaixaRenda, Quando(0, Renda, 1500m)), Calculo(1, BaixaRenda, Quando(0, Renda, 3000m)));

        lida.Coleta.RegrasDerivacao.Should().ContainSingle();
        Causas(lida).Should().Equal(("/coleta/calculosDosDados/1/codigoDoDado", ConfiguracaoDerivacaoDadoErrorCodes.CodigoDadoDuplicado));
    }

    [Fact(DisplayName = "O campo recusado de um grupo recusa o grupo inteiro, no caminho do campo, e os dois são registrados como não adotados")]
    public void CampoRecusadoDoGrupo_RecusaOGrupo()
    {
        ColetaLida lida = Ler(DoFormulario(0).ComGrupos(Grupo(0, "FAMILIARES", 1, Item(0, "DADO_QUE_NAO_EXISTE", 1))));

        lida.Coleta.GruposColetados.Should().BeEmpty();
        Causas(lida).Should().Equal(("/formularios/0/grupos/0/subitens/0/codigoDoDado", "ItemFormulario.DadoDesconhecido"));
        lida.Origem.GrupoEnviadoSemAdocao("FAMILIARES").Should().BeTrue();
        lida.Origem.DadoEnviadoSemAdocao("DADO_QUE_NAO_EXISTE").Should().BeTrue();
    }

    private static CadastrosCitadosNoDocumento CadastrosComTermo() =>
        new(DocumentoLidoDeTeste.LidoEm)
        {
            Catalogo = new()
            {
                DadosDoCandidato = CadastrosDaColeta().Catalogo.DadosDoCandidato,
                VersoesDeTermo = new Dictionary<(string, int), VersaoTermoEscolhida> { [("TERMO_VERACIDADE", 1)] = Termo("TERMO_VERACIDADE", 1) },
            },
        };

    [Fact(DisplayName = "Os dados do candidato e as versões de termo se acham pelo código, e o código ausente ou em branco não é achado")]
    public void Cadastros_Acham_PeloCodigo()
    {
        CadastrosCitadosNoDocumento cadastros = CadastrosComTermo();

        cadastros.DadoDoCandidato(Renda).Should().NotBeNull();
        cadastros.DadoDoCandidato(null).Should().BeNull();
        cadastros.DadoDoCandidato("DADO_QUE_NAO_EXISTE").Should().BeNull();
        cadastros.VersaoDeTermo("TERMO_VERACIDADE", 1).Should().NotBeNull();
        cadastros.VersaoDeTermo("TERMO_VERACIDADE", 2).Should().BeNull();
        cadastros.VersaoDeTermo(null, 1).Should().BeNull();
        cadastros.VersaoDeTermo("TERMO_VERACIDADE", null).Should().BeNull();
    }

    [Fact(DisplayName = "A restrição de valor e o impedimento do item são lidos pela forma da tela, e a restrição recusada aponta a posição dela")]
    public void RestricaoEImpedimento_SaoLidosPelaFormaDaTela()
    {
        ImpedimentoNoDocumento impedimento = new([[new(Renda, "MAIOR_IGUAL", System.Text.Json.JsonSerializer.SerializeToElement(10000))]], "Renda acima do limite do processo.");
        ItemNoDocumento conforme = Item(0, Renda, 1) with { Restricoes = [new(0, "FAIXA_NUMERICA") { Minimo = "0", Maximo = "10000" }], Impedimento = impedimento };
        ItemNoDocumento recusado = Item(1, RendaDoMembro, 2) with { Restricoes = [new(0, "TIPO_QUE_NAO_EXISTE")] };

        ColetaLida lida = Ler(DoFormulario(0).ComItens(conforme, recusado));

        lida.Coleta.Campos.Select(static campo => campo.DadoCodigo).Should().Equal(Renda);
        lida.Coleta.Campos.Single().Impedimento.Should().NotBeNull();
        Causas(lida).Select(static causa => causa.Ponteiro).Should().Equal("/formularios/0/itens/1/restricoes/0");
    }
}
