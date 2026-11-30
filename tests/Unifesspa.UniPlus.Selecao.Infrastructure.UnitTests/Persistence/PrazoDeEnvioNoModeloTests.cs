namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.TestSupport;

public sealed class PrazoDeEnvioNoModeloTests
{
    [Theory]
    [InlineData("inicio_do_envio")]
    [InlineData("fim_do_envio")]
    public void Coluna_DoPrazo_EOpcionalEComentada(string nome)
    {
        ColunaDoModelo coluna = ModeloDaSelecao.Colunas("formularios_processo").Single(c => c.Nome == nome);
        coluna.Anulavel.Should().BeTrue();
        coluna.Comentario.Should().NotBeNullOrWhiteSpace();
        string propriedade = nome == "inicio_do_envio" ? "Inicio" : "Fim";
        IProperty mapeada = ModeloDaSelecao.PropriedadeDoTipoProprio(typeof(FormularioProcesso), nameof(FormularioProcesso.PrazoDeEnvio), propriedade);
        mapeada.GetColumnType().Should().Be("timestamptz");
        ClassificacaoDeProtecaoNoModelo.Resolver(mapeada).Should().Be(ClassificacaoDeProtecao.Publico);
    }
}
