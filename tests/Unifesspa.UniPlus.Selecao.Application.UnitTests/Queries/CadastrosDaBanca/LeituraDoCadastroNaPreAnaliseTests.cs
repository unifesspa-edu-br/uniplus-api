namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.CadastrosDaBanca;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>A banca de pré-análise lê os cadastros dela como a de análise, e não tem parecer a registrar.</summary>
public sealed class LeituraDoCadastroNaPreAnaliseTests
{
    private static readonly PermissaoSelecao[] DeQuemAvalia = [PermissaoSelecao.AvaliacoesAvaliar, PermissaoSelecao.AvaliacoesConsultar];

    [Fact(DisplayName = "Quem faz a pré-análise abre o cadastro, vê os documentos da etapa e nenhum item a decidir nem impedimento de parecer")]
    public async Task Abrir_NaPreAnalise_TrazOsDocumentosSemNadaADecidir()
    {
        CenarioDaConsultaDosCadastros cenario = new(BancaDePreAnaliseDeTeste.Criar(), DeQuemAvalia);
        cenario.Exigencias.Add(ExigenciaDaEtapaDeTeste.Exigir(cenario.Etapa.Id, ClassificacaoDeProtecao.Pessoal));
        CadastroRecebido cadastro = cenario.Receber(cenario.Publicar(), cenario.Designacao);
        cenario.EnviarHabilitacao(cadastro.Encaminhamento.ConvocacaoId, "BAIXA");

        CadastroAbertoDto aberto = (await cenario.AbrirAsync(cadastro.Avaliacao.Id)).Value!;

        ItemDoCadastroDto item = aberto.Itens.Should().ContainSingle().Subject;
        item.Exigencia.Id.Should().Be(cenario.Exigencias[0].DocumentoExigido!.Id);
        item.ItemId.Should().BeNull();
        aberto.ImpedimentosDoParecer.Should().BeNull();
        aberto.ParecerVigente.Should().BeNull();
    }
}
