namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos.Reexame;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DadosDaEtapa;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Testes.Compartilhado.ExigenciaDaEtapaDeTeste;

public sealed class ReexameSemAcessoTests
{
    // Sem saber se a pessoa passa pela etapa, o cadastro não tem o que analisar, mas o arquivo veio no recurso e continua fechado.
    [Fact(DisplayName = "Com o público da etapa indefinido, o documento reenviado no recurso fica sem acesso")]
    public async Task PublicoIndefinido_DocumentoReenviado_SemAcesso()
    {
        CenarioDosDocumentosDoCadastro cenario = new(ExibicaoDeTeste.Quando(CenarioDosDadosAnalisados.RendaDeclarada, Operador.Igual, "BAIXA"));
        RegraDeComprovacao regra = Exigir(cenario.Etapa.Id, ClassificacaoDeProtecao.Pessoal);
        CadastroALer convocado = await cenario.ConvocarAsync(cenario.Processo.Publicar([cenario.Etapa], regra));
        ArquivoDaApresentacao arquivo = cenario.Entregar(cenario.Inscricao, regra).Single();
        AvaliacaoDaConvocacao avaliacao = AvaliacaoDaConvocacao.Do(convocado.Cadastro.Encaminhamento);
        ItensDoCadastro doCadastro = await cenario.ListarItensAsync(convocado with { AvaliacaoId = avaliacao.Id });
        Guid exigencia = regra.DocumentoExigido!.Id;

        ReexameLido lido = new(Reexame(avaliacao, convocado, exigencia, arquivo), [], null!, doCadastro, [], null!);

        lido.ItensSemAcesso().Should().Equal(ItemDaAnalise.IdentificadorDe(avaliacao.Id, exigencia, null));
    }

    private static ReexameDoRecurso Reexame(
        AvaliacaoDaConvocacao avaliacao, CadastroALer cadastro, Guid exigencia, ArquivoDaApresentacao arquivo)
    {
        EncaminhamentoDaConvocacao encaminhamento = cadastro.Cadastro.Encaminhamento;
        DocumentoReenviadoNoRecurso documento = DocumentoReenviadoNoRecurso.De(Guid.CreateVersion7(),
            new(arquivo.Id, exigencia, null, "Documento fictício", HashSha256: null), Guid.CreateVersion7(), encaminhamento.BancaId);

        return new(Guid.CreateVersion7(), DateTimeOffset.UnixEpoch, new(avaliacao, encaminhamento), [new(documento, arquivo)])
        {
            PrazoDeRecursoId = Guid.CreateVersion7(),
        };
    }
}
