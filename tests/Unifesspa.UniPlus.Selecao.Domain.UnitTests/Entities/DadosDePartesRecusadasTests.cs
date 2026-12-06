namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Exigencias;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.ColetaLidaDeTeste;

public sealed class DadosDePartesRecusadasTests
{
    [Fact]
    public void FormularioRecusado_DadoCitadoPorCalculo_ConservaSomenteCausaDoFormulario()
    {
        DeclaracoesDoDocumento documento = new(DocumentoLidoDeTeste.Identificacao(), Fases())
        {
            Formularios = [DoFormulario(0, fase: "ausente").ComItens(Item(0, Renda, 1))],
            CalculosDosDados = [Calculo(0, BaixaRenda, Quando(0, Renda, 1))],
        };
        ColetaLida lida = Ler(documento, CadastrosDaColeta());
        ConfiguracaoDeclarada configuracao = Configuracao(lida);
        lida.Origem.PartesRecusadas.Select(static parte => (parte.Causa.Field, parte.Causa.Error.Code))
            .Concat(PendenciasDosDados.RecusasDeDadosCitados(configuracao).Select(static recusa => (recusa.Field, recusa.Error.Code)))
            .Should().Equal(("/formularios/0/faseChave", "FormularioProcesso.FaseForaDoCronograma"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Exigencia_DadoRecusadoOuAusente_RecusaApenasAusente(bool recusado)
    {
        ColetaLida lida = Ler(DoFormulario(0).ComItens(Item(0, recusado ? "DADO_AUSENTE" : Renda, 1)));
        ConfiguracaoDeclarada configuracao = Configuracao(lida, "DADO_AUSENTE");
        ProtecaoVigenteDasExigencias protecao = new(new Dictionary<string, ClassificacaoDeProtecao>(),
            new Dictionary<Guid, ProtecaoDoDocumento>(), new HashSet<string>(), new HashSet<Guid>());
        IEnumerable<(string? Field, string Code)> causas = lida.Origem.PartesRecusadas.Select(static parte => (parte.Causa.Field, parte.Causa.Error.Code))
            .Concat(ProtecaoDasExigencias.RecusasDoDadoComprovadoForaDoProcesso(configuracao, protecao).Select(static recusa => (recusa.Field, recusa.Error.Code)));
        causas.Should().Equal(recusado
            ? [("/formularios/0/itens/0/codigoDoDado", "ItemFormulario.DadoDesconhecido")]
            : [("documentosExigidos.exigencias[0].dadosComprovados[0]", DocumentoExigido.DadoComprovadoForaDoProcesso)]);
    }

    private static ConfiguracaoDeclarada Configuracao(ColetaLida lida, string? dado = null)
    {
        ConfiguracaoDeclarada original = ProcessoConformeFactory.Criar().Declaracao();
        DocumentoExigido exigencia = new DocumentoExigidoBuilder().ComDados([dado ?? "DADO_AUSENTE"]).Criar().Value!;
        ExigenciasDeclaradas exigencias = dado is null ? original.Exigencias : new([exigencia], original.Exigencias.RegrasDeComprovacao);
        return new(original.Identidade, original.Cronograma, original.Avaliacao, original.Vagas, exigencias, lida.Coleta, original.DivulgacaoETaxa)
        { Origem = lida.Origem };
    }
}
