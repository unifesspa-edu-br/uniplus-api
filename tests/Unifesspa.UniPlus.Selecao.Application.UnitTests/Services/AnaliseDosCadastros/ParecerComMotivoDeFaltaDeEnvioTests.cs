namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AnaliseDosCadastros;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Commands.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DadosDaEtapa;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;

public sealed class ParecerComMotivoDeFaltaDeEnvioTests
{
    [Theory(DisplayName = "No parecer por documento, o motivo de falta de envio é recusado como inválido; o outro motivo não")]
    [InlineData("SEM_ENVIO", true)]
    [InlineData(null, false)]
    public async Task Preparar_MotivoDoDocumento(string? subclassificacao, bool recusado)
    {
        CenarioDaConsultaDosCadastros cenario = new(PermissaoSelecao.AvaliacoesAvaliar, PermissaoSelecao.AvaliacoesConsultar);
        cenario.Exigencias.Add(ExigenciaDaEtapaDeTeste.Exigir(cenario.Etapa.Id, ClassificacaoDeProtecao.Pessoal));
        CadastroRecebido cadastro = cenario.Receber(cenario.Publicar(), cenario.Designacao);
        cenario.EnviarHabilitacao(cadastro.Encaminhamento.ConvocacaoId, "BAIXA");
        MotivoDeDecisaoDoProcesso motivo = cenario.Motivo(TipoMotivoDeDecisao.AnaliseDocumental, "M1", subclassificacao: subclassificacao);
        cenario.Motivos.ListarDaVersaoPublicadaAsync(cenario.Processo.ProcessoId, 1, Arg.Any<CancellationToken>()).Returns([motivo]);
        Guid? item = (await cenario.AbrirAsync(cadastro.Avaliacao.Id)).Value!.Itens.Single().ItemId;
        ParecerInformado parecer = new(null, null,
            [new DecisaoInformada(item, "NAO_ACEITO", motivo.MotivoDeDecisaoOrigemId, "O documento não atende.", [], null, null)], []);

        DocumentosDoParecer documentos = (await LerAsync(cenario, cadastro)).Value!.Documentos!;
        Result<ParecerPreparado> preparado = await new PreparoDoParecer(cenario.Cifrador, cenario.Avaliacoes).PrepararAsync(parecer,
            new(cadastro.Avaliacao, cadastro.Avaliacao.DesignacaoId!.Value, documentos.Itens, documentos.ItensSemAcesso, documentos.Arquivos,
                documentos.Conteudo), CancellationToken.None);

        preparado.Errors.Any(static erro => erro.Error.Code == ParecerDaBancaErrorCodes.MotivoInvalido).Should().Be(recusado);
    }

    private static Task<Result<CadastroLidoAntesDasTravas>> LerAsync(CenarioDaConsultaDosCadastros cenario, CadastroRecebido cadastro)
    {
        (LeituraDosCadastros envios, ApuracaoDosCadastros apuracao) = cenario.LeituraDosEnvios();
        AcessoAoConteudoDoCadastro acesso = cenario.Conteudo();
        ConteudoLidoPelaBanca conteudos = new(cenario.Motivos, new ItensDeConferenciaDoCadastro(envios, apuracao, acesso, cenario.Escolhas),
            new ItensDoCadastroAberto(new(acesso, envios, apuracao)));
        LeituraDoCadastroAntesDasTravas leitura = new(new(cenario.Verificador, cenario.Designacoes, cenario.Autoria()), cenario.Reader,
            cenario.Cadastros(), conteudos, new(cenario.Comprovantes));

        return leitura.LerAsync(cenario.Ato, cenario.Processo.ProcessoId, cadastro.Avaliacao.Id, BancaQueAnalisaCadastros.QueDistribui,
            CancellationToken.None);
    }
}
