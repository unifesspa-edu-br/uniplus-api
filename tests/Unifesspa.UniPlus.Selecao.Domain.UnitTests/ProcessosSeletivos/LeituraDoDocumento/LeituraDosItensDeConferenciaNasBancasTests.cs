namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Conferencia;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using Xunit;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.DocumentoLidoDeTeste;

/// <summary>Documento sem itens não declara; com itens, grava na ordem lida, ; recusa deixa só a banca de fora.</summary>
public sealed class LeituraDosItensDeConferenciaNasBancasTests
{
    private static FaseNoDocumento FaseCom(params BancaNoDocumento[] bancas) => Fase(0, "recurso", "RECURSO") with { Bancas = bancas };

    private static ItemDeConferenciaDeclarado Item(string? chave, string? texto = "Verificar.") => new(chave, texto);

    private static IdentificacaoECronogramaLidos Ler(IReadOnlyList<ItemDeConferenciaDeclarado>? itens) =>
        IdentificacaoECronogramaLidos.Ler(
            new(Identificacao(), [FaseCom(Banca(0, "banca_0", "ANALISE_RECURSOS", [], null) with { ItensDeConferencia = itens })]), CadastrosComDados());

    internal static CadastrosCitadosNoDocumento CadastrosComDados() => ComDados(Cadastros("AC", "AC_PCD"));

    private static CadastrosCitadosNoDocumento ComDados(CadastrosCitadosNoDocumento origem)
    {
        return new(origem.LidoEm)
        {
            Unidades = origem.Unidades,
            TiposDeProcesso = origem.TiposDeProcesso,
            TiposFase = origem.TiposFase,
            TiposDeBanca = origem.TiposDeBanca,
            CategoriasDeDocumento = origem.CategoriasDeDocumento,
            Localidades = origem.Localidades,
            VagasEExigencias = origem.VagasEExigencias,
            Catalogo = origem.Catalogo with
            {
                DadosDoCandidato = DadosDoCatalogo()
            }
        };
    }

    private static Dictionary<string, DadoDoCandidatoCitado> DadosDoCatalogo()
    {
        string[] codigos = ["DADO", "PRIMEIRO", "SEGUNDO", "TERCEIRO"];
        return codigos.ToDictionary(
            static codigo => codigo, static codigo => ColetaLidaDeTeste.Dado(codigo, TipoDoDado.SimOuNao));
    }

    [Fact(DisplayName = "O campo ausente não declara itens")]
    public void Ausente_SemItens() =>
        Ler(null).Cronograma.ConferenciasDasBancas.Da(ChaveLocal.Criar("banca_0").Value).Itens.Should().BeEmpty();

    [Fact(DisplayName = "Os itens lidos ficam na ordem do documento")]
    public void Itens_NaOrdemDoDocumento()
    {
        ConferenciaDaBancaDeclarada banca = Ler([Item("b"), Item("a", "Outro."), Item("c")]).Cronograma.ConferenciasDasBancas.Da(ChaveLocal.Criar("banca_0").Value);

        banca.Itens.Select(static item => (item.Chave.Valor, item.Posicao)).Should().Equal(("b", 1), ("a", 2), ("c", 3));
    }

    [Fact(DisplayName = "Chave repetida, e texto longo deixam a banca de fora e acumulam com o ponteiro de cada item")]
    public void Recusas_AcumulamEDeixamABancaDeFora()
    {
        IdentificacaoECronogramaLidos lidos = Ler([Item("a", new string('x', 501)), Item("a")]);

        lidos.Cronograma.CronogramaFases.Single().BancasRequeridas.Should().BeEmpty();
        PartesRecusadas(lidos).Should().Equal(
            ("/cronograma/fases/0/bancasRequeridas/0/itensDeConferencia/0/texto", DocumentoDaConfiguracaoErrorCodes.AcimaDoLimite),
            ("/cronograma/fases/0/bancasRequeridas/0/itensDeConferencia/1/chave", DocumentoDaConfiguracaoErrorCodes.ChaveRepetida));
    }

    [Fact(DisplayName = "A importação de uma lista com 201 itens é recusada no ponteiro da lista")]
    public void ListaAcimaDoLimite_RecusaNaImportacao()
    {
        IdentificacaoECronogramaLidos lidos = Ler([.. Enumerable.Range(1, 201).Select(static numero => Item($"item_{numero}"))]);

        PartesRecusadas(lidos).Should().Equal(
            ("/cronograma/fases/0/bancasRequeridas/0/itensDeConferencia", DocumentoDaConfiguracaoErrorCodes.AcimaDoLimite));
        Mensagens(lidos).Should().Equal("A lista de conferência tem até 200 itens.");
    }

    [Fact(DisplayName = "Condições omitidas e preenchidas são aceitas")]
    public void Condicoes_AusenteEPreenchida_SaoAceitas()
    {
        ItemDeConferenciaDeclarado geral = Item("geral");
        ItemDeConferenciaDeclarado alguns = Item("alguns") with { Condicoes = [[Comparacao("DADO", "IGUAL", true)]] };
        ItemDeConferencia[] itens = Ler([geral, alguns]).Cronograma.ConferenciasDasBancas.Da(ChaveLocal.Criar("banca_0").Value).Itens.ToArray();
        itens.Select(static item => item.CondicoesDeclaradas).Should().Equal(false, true);
        itens.Select(static item => item.Condicoes.Count).Should().Equal(0, 1);
    }

    [Fact(DisplayName = "Alternativa vazia acumula com recusas de outros itens")]
    public void AlternativaVazia_AcumulaComChaveEOperador()
    {
        IdentificacaoECronogramaLidos lidos = Ler([Item(null) with { Condicoes = [[]] }, Item("outro") with { Condicoes = [[Comparacao("DADO", "INVALIDO", true)]] }]);
        PartesRecusadas(lidos).Select(static recusa => recusa.Item1).Should().Equal(
            "/cronograma/fases/0/bancasRequeridas/0/itensDeConferencia/0/chave",
            "/cronograma/fases/0/bancasRequeridas/0/itensDeConferencia/0/condicoes/0",
            "/cronograma/fases/0/bancasRequeridas/0/itensDeConferencia/1/condicoes/0/0/operador");
    }

    [Theory(DisplayName = "Operandos de lista e alternativas preservam a ordem")]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(3)]
    public void Lista_ConservaValoresEOrdem(int quantidade)
    {
        string[] valores = new[] { "primeiro", "segundo", "terceiro" }[..quantidade];
        ItemDeConferenciaDeclarado item = Item("item") with { Condicoes = [[Comparacao("PRIMEIRO", "ALGUM_DE", valores), Comparacao("SEGUNDO", "IGUAL", true)], [Comparacao("TERCEIRO", "NENHUM_DE", valores)]] };
        ComparacaoDoItemDeConferencia[] condicoes = Ler([item]).Cronograma.ConferenciasDasBancas.Da(ChaveLocal.Criar("banca_0").Value).Itens.Single().Condicoes.ToArray();
        condicoes.Select(static condicao => condicao.CodigoDoDado).Should().Equal("PRIMEIRO", "SEGUNDO", "TERCEIRO");
        condicoes[0].Valores.Select(static valor => valor.Texto).Should().Equal(valores);
        condicoes[2].Valores.Select(static valor => valor.Texto).Should().Equal(valores);
    }

    [Fact(DisplayName = "Dado desconhecido aponta a condição e acumula com outra recusa")]
    public void DadoDesconhecido_AcumulaNoCaminhoDoDocumento()
    {
        IdentificacaoECronogramaLidos lidos = Ler([Item(null) with { Condicoes = [[Comparacao("INEXISTENTE", "IGUAL", true)]] }]);
        PartesRecusadas(lidos).Should().Equal(
            ("/cronograma/fases/0/bancasRequeridas/0/itensDeConferencia/0/chave", DocumentoDaConfiguracaoErrorCodes.ValorInvalido),
            ("/cronograma/fases/0/bancasRequeridas/0/itensDeConferencia/0/condicoes/0/0/codigoDoDado", PredicadoDnfErrorCodes.DadoDesconhecido));
    }

    [Fact(DisplayName = "Condição vazia aponta o campo e acumula com outra recusa")]
    public void CondicoesVazias_AcumulamComChaveInvalida()
    {
        IdentificacaoECronogramaLidos lidos = Ler([Item(null) with { Condicoes = [] }]);
        PartesRecusadas(lidos).Should().Equal(
            ("/cronograma/fases/0/bancasRequeridas/0/itensDeConferencia/0/chave", DocumentoDaConfiguracaoErrorCodes.ValorInvalido),
            ("/cronograma/fases/0/bancasRequeridas/0/itensDeConferencia/0/condicoes", "ClausulaDnf.ClausulaVazia"));
    }

    [Fact(DisplayName = "Dado desconhecido em banca de etapa aponta a posição da condição")]
    public void DadoDesconhecido_NaEtapa_ApontaOCaminho()
    {
        ItemDeConferenciaDeclarado item = Item("item") with { Condicoes = [[Comparacao("INEXISTENTE", "IGUAL", true)]] };
        BancaNoDocumento banca = EtapasLidasDeTeste.BancaDaEtapa(0, "banca") with { ItensDeConferencia = [item] };
        EtapasLidas lidas = EtapasLidasDeTeste.Ler(EtapasLidasDeTeste.ComBancas(EtapasLidasDeTeste.Etapa(0, "etapa"), banca));
        EtapasLidasDeTeste.PartesRecusadas(lidas).Should().ContainSingle().Which.Should().Be(
            ("/etapas/0/bancas/0/itensDeConferencia/0/condicoes/0/0/codigoDoDado", PredicadoDnfErrorCodes.DadoDesconhecido));
    }

    private static CondicaoSobreDadoNoDocumento Comparacao(string dado, string operador, object valor) =>
        new(dado, operador, JsonSerializer.SerializeToElement(valor));
}
