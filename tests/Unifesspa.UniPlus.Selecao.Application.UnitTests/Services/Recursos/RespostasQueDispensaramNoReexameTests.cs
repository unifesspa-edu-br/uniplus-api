namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Recursos;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos.Reexame;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DadosDaEtapa;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class RespostasQueDispensaramNoReexameTests
{
    [Fact(DisplayName = "A resposta que dispensou documento aparece com o documento dispensado")]
    public async Task AbrirAsync_RespostaDispensaDocumento_RetornaRespostaEDocumento()
    {
        CenarioDaConsultaDosCadastros cenario = new(PermissaoSelecao.AvaliacoesAvaliar);
        cenario.Processo.Responder(CenarioDosDadosAnalisados.Escola, "PRIVADA");
        RegraDeComprovacao dispensavel = ExigenciaDaEtapaDeTeste.Exigir(cenario.Etapa.Id, ClassificacaoDeProtecao.Pessoal,
            (CenarioDosDadosAnalisados.Escola, "PUBLICA"));

        ReexameAbertoDto aberto = await AbrirAsync(cenario, dispensavel);

        RespostaQueDispensouDto linha = aberto.RespostasQueDispensaram.Should().ContainSingle().Subject;
        linha.Resposta.DadoCodigo.Should().Be(CenarioDosDadosAnalisados.Escola);
        linha.Resposta.Valor!.Value.GetProperty("codigo").GetString().Should().Be("PRIVADA");
        linha.Documentos.Should().ContainSingle().Which.Exigencia.Id.Should().Be(dispensavel.DocumentoExigido!.Id);
    }

    [Fact(DisplayName = "A lista vem vazia quando nenhuma resposta dispensou documento")]
    public async Task AbrirAsync_NenhumaRespostaDispensaDocumento_RetornaListaVazia()
    {
        CenarioDaConsultaDosCadastros cenario = new(PermissaoSelecao.AvaliacoesAvaliar);
        cenario.Processo.Responder(CenarioDosDadosAnalisados.Escola, "PUBLICA");
        RegraDeComprovacao exigencia = ExigenciaDaEtapaDeTeste.Exigir(cenario.Etapa.Id, ClassificacaoDeProtecao.Pessoal,
            (CenarioDosDadosAnalisados.Escola, "PUBLICA"));

        ReexameAbertoDto aberto = await AbrirAsync(cenario, exigencia);

        aberto.RespostasQueDispensaram.Should().NotBeNull().And.BeEmpty();
    }

    private static async Task<ReexameAbertoDto> AbrirAsync(CenarioDaConsultaDosCadastros cenario, RegraDeComprovacao condicional)
    {
        RegraDeComprovacao reenviado = ExigenciaDaEtapaDeTeste.Exigir(cenario.Etapa.Id, ClassificacaoDeProtecao.Pessoal);
        cenario.Exigencias.AddRange([condicional, reenviado]);
        CadastroRecebido cadastro = cenario.Receber(cenario.Publicar());
        Result<ReexameAbertoDto> resultado = await new AberturaDoReexameDeTeste(cenario).AbrirReexameAsync(cadastro, reenviado.DocumentoExigido!);
        resultado.IsSuccess.Should().BeTrue();
        return resultado.Value!;
    }
}

internal sealed class AberturaDoReexameDeTeste(CenarioDaConsultaDosCadastros cenario)
{
    internal Task<Result<ReexameAbertoDto>> AbrirReexameAsync(CadastroRecebido cadastro, DocumentoExigido exigencia)
    {
        Guid recursoId = Guid.CreateVersion7();
        ArquivoDaApresentacao arquivo = cenario.Documentos.Entregar(cenario.EnvioDaInscricao, exigencia, membro: null).Single();
        ItemDoParecer recusa = CriarRecusa(cadastro, exigencia);
        DocumentoReenviadoNoRecurso documento = DocumentoReenviadoNoRecurso.De(Guid.CreateVersion7(),
            new(arquivo.Id, exigencia.Id, null, "Documento fictício", HashSha256: null), recusa.Id, cenario.Banca.Id);
        ReexameDoRecurso reexame = new(cenario.Processo.ProcessoId, CenarioDaConsultaDosCadastros.Instante.AddDays(-1), cadastro, [new(documento, arquivo)])
        {
            PrazoDeRecursoId = Guid.CreateVersion7(),
        };
        return Abertura(reexame, recusa).AbrirAsync(new(cenario.Processo.ProcessoId, cenario.Ato, recursoId), CancellationToken.None);
    }

    private static ItemDoParecer CriarRecusa(CadastroRecebido cadastro, DocumentoExigido exigencia)
    {
        Guid itemId = ItemDaAnalise.IdentificadorDe(cadastro.Avaliacao.Id, exigencia.Id, null);
        ItemDaAnalise item = new(itemId, exigencia.Id, null, true, false, false);
        ItemCifradoDoParecer cifrado = new(Guid.CreateVersion7(), itemId, Guid.CreateVersion7(), ConteudoCifradoDoParecer.Reidratar([1]));
        return ItemDoParecer.Do(Guid.CreateVersion7(), item, cifrado);
    }

    private AberturaDoReexame Abertura(ReexameDoRecurso reexame, ItemDoParecer recusa)
    {
        IReexamesDosRecursos reexames = Reexames(reexame, recusa);
        (LeituraDosCadastros leitura, ApuracaoDosCadastros apuracao) = cenario.LeituraDosEnvios();
        ItensDoCadastroAberto itens = new(new(cenario.Conteudo(), leitura, apuracao));
        ConteudoLidoPelaBanca conteudos = new(cenario.Motivos, cenario.ItensDeConferencia(), itens);
        LeituraDoReexame leituraDoReexame = new(reexames, cenario.QuemLe(), cenario.Cadastros(), itens, conteudos, DocumentosDoRecurso(), cenario.Relogio);
        return new(leituraDoReexame, new(reexames, cenario.Cifrador), cenario.Projecao(), cenario.Numeros);
    }

    private IReexamesDosRecursos Reexames(ReexameDoRecurso reexame, ItemDoParecer recusa)
    {
        IReexamesDosRecursos reexames = Substitute.For<IReexamesDosRecursos>();
        reexames.ObterAsync(default, default, default, default).ReturnsForAnyArgs(reexame);
        reexames.ListarConclusoesAsync(default, default, default).ReturnsForAnyArgs([]);
        reexames.ListarRecusasAsync(default!, default).ReturnsForAnyArgs([recusa]);
        cenario.Cifrador.DecifrarItemAsync(default, default!, default).ReturnsForAnyArgs(new ConteudoDoItemDoParecer(
            recusa.Id, ResultadoDoItemDoParecer.NaoAceito, null, [], "Documento recusado.", new ArquivosAnalisados(0, null))
        { DataDeEmissao = null, DataDeVencimento = null });
        return reexames;
    }

    private IDocumentosDoRecurso DocumentosDoRecurso()
    {
        IDocumentosDoRecurso documentos = Substitute.For<IDocumentosDoRecurso>();
        documentos.ObterPreenchimentoAsync(default, default, default).ReturnsForAnyArgs(new PreenchimentoDoRecurso(
            Guid.CreateVersion7(), cenario.Processo.InscricaoId, Guid.CreateVersion7()));
        DocumentosDosEnvios enviados = cenario.Documentos.Dos([cenario.EnvioDaInscricao], []);
        documentos.ListarArquivosAsync(default!, default).ReturnsForAnyArgs(new ArquivosDoRecurso(enviados.Apresentacoes, enviados.Arquivos));
        return documentos;
    }
}
